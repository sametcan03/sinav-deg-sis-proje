using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Ek puanlar: seçili ya da tüm öğrencilere bonus, Excel'den proje puanı. Ek puanlar ham puana eklenir;
/// düzeltilmiş puan sınavın toplam puanını aşmaz. Devamsız öğrenciye ek puan verilmez.
/// </summary>
public class AdjustmentService(
    IAppDbContext db, ICurrentUser currentUser, ExamAccess access, ISpreadsheetReader reader, GradingService grading,
    IAuditLogWriter? audit = null)
{
    public static readonly string[] ProjectScoreColumns = ["PROJENOTU", "PROJE NOTU", "PROJE", "PROJEPUANI", "EKPUAN", "PUAN", "NOT"];

    public async Task<List<ScoreAdjustmentDto>> ListAsync(Guid examId, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        return await db.ScoreAdjustments.AsNoTracking()
            .Where(a => a.ExamResult.ExamId == examId)
            .OrderBy(a => a.ExamResult.Student.StudentNo).ThenBy(a => a.CreatedAt)
            .Select(a => new ScoreAdjustmentDto(a.Id, a.ExamResultId, a.ExamResult.StudentId, a.ExamResult.Student.StudentNo,
                a.ExamResult.Student.FullName, a.Kind.ToString(), a.Amount, a.Reason, a.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<AdjustmentResultDto> AddBonusAsync(Guid examId, BonusRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);
        ValidateAmount(request.Amount);

        var query = db.ExamResults.Where(r => r.ExamId == examId && r.Attendance == AttendanceStatus.Present);
        if (request.StudentIds is { Count: > 0 } ids)
            query = query.Where(r => ids.Contains(r.StudentId));
        var results = await query.Select(r => r.Id).ToListAsync(ct);
        if (results.Count == 0)
            throw new BadRequestException("Ek puan verilecek (sınava girmiş) öğrenci bulunamadı.");

        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Bonus" : request.Reason.Trim().Truncate(500);
        foreach (var resultId in results)
            db.ScoreAdjustments.Add(New(resultId, AdjustmentKind.Bonus, request.Amount, reason));
        await db.SaveChangesAsync(ct);
        await grading.RecalculateFinalScoresAsync(exam, ct);
        return new AdjustmentResultDto(results.Count, []);
    }

    /// <summary>Excel'deki proje puanlarını ek puan olarak yazar; önceki proje puanlarının yerini alır.</summary>
    public async Task<AdjustmentResultDto> ImportProjectScoresAsync(Guid examId, string fileName, byte[] data, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);

        var table = SheetTable.Read(reader, fileName, data, ClassListService.StudentNoColumns, ProjectScoreColumns);
        var noCol = table.Column(ClassListService.StudentNoColumns);
        var scoreCol = table.Column(ProjectScoreColumns);

        var results = await db.ExamResults.Where(r => r.ExamId == examId)
            .Select(r => new { r.Id, r.Student.StudentNo, r.Attendance })
            .ToDictionaryAsync(r => r.StudentNo, ct);
        var warnings = new List<string>();
        var scores = new Dictionary<Guid, decimal>();
        foreach (var (row, cells) in table.DataRows())
        {
            var no = SheetTable.Cell(cells, noCol);
            if (!SheetTable.TryParseScore(SheetTable.Cell(cells, scoreCol), out var score))
            {
                warnings.Add($"Satır {row}: puan sayı değil, atlandı.");
                continue;
            }
            if (score is not { } value || value == 0)
                continue;
            if (!results.TryGetValue(no, out var result))
                warnings.Add($"Satır {row}: {no} numaralı öğrencinin bu sınavda sonucu yok.");
            else if (result.Attendance != AttendanceStatus.Present)
                warnings.Add($"Satır {row}: {no} sınava girmemiş; ek puan verilmedi.");
            else if (Math.Abs(value) > exam.MaxScore || decimal.Round(value, 2) != value)
                warnings.Add($"Satır {row}: puan geçersiz ({value}).");
            else
                scores[result.Id] = value;
        }

        db.ScoreAdjustments.RemoveRange(await db.ScoreAdjustments
            .Where(a => a.ExamResult.ExamId == examId && a.Kind == AdjustmentKind.Project).ToListAsync(ct));
        foreach (var (resultId, value) in scores)
            db.ScoreAdjustments.Add(New(resultId, AdjustmentKind.Project, value, $"Proje puanı ({Path.GetFileName(fileName)})".Truncate(500)));
        await db.SaveChangesAsync(ct);
        await grading.RecalculateFinalScoresAsync(exam, ct);
        return new AdjustmentResultDto(scores.Count, warnings);
    }

    public async Task DeleteAsync(Guid examId, Guid adjustmentId, CancellationToken ct, string? reason = null)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);
        var why = RemovalReason(exam, reason);
        var adjustment = await db.ScoreAdjustments
                .FirstOrDefaultAsync(a => a.Id == adjustmentId && a.ExamResult.ExamId == examId, ct)
            ?? throw new NotFoundException("Ek puan bulunamadı.");
        db.ScoreAdjustments.Remove(adjustment);
        await db.SaveChangesAsync(ct);
        await grading.RecalculateFinalScoresAsync(exam, ct);
        await AuditRemovalAsync(examId, 1, why, ct);
    }

    /// <summary>Sınavdaki tüm ek puanları (ya da yalnızca bir türü) kaldırır.</summary>
    public async Task ClearAsync(Guid examId, AdjustmentKind? kind, CancellationToken ct, string? reason = null)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);
        var query = db.ScoreAdjustments.Where(a => a.ExamResult.ExamId == examId);
        if (kind is { } k)
            query = query.Where(a => a.Kind == k);
        var removed = await query.ToListAsync(ct);
        if (removed.Count == 0)
            return;
        var why = RemovalReason(exam, reason);
        db.ScoreAdjustments.RemoveRange(removed);
        await db.SaveChangesAsync(ct);
        await grading.RecalculateFinalScoresAsync(exam, ct);
        await AuditRemovalAsync(examId, removed.Count, why, ct);
    }

    /// <summary>
    /// Yönerge 3: "Her değişiklikte eski/yeni değer, kullanıcı, tarih ve gerekçe saklanır." Kesinleşmiş (taslak olmayan)
    /// sınavda ek puan kaldırmak notu değiştirir; gerekçe zorunludur. Eski/yeni değer denetim kaydında (silinen ek puan ve
    /// sonucun düzeltilmiş puanı), gerekçe ayrı bir denetim satırında saklanır.
    /// </summary>
    private static string? RemovalReason(Exam exam, string? reason)
    {
        var text = reason?.Trim();
        if (exam.Status != ExamStatus.Draft && (text is null || text.Length < 5))
            throw new BadRequestException("Tamamlanmış sınavda ek puan kaldırmak notu değiştirir; gerekçe yazın (en az 5 karakter).");
        return string.IsNullOrEmpty(text) ? null : text.Truncate(500);
    }

    private Task AuditRemovalAsync(Guid examId, int count, string? reason, CancellationToken ct) =>
        audit is null || reason is null ? Task.CompletedTask
            : audit.WriteAsync(new AuditEntry(currentUser.UserId, currentUser.Email ?? "system", AuditActions.Delete, nameof(ScoreAdjustment),
                examId, $"{count} ek puan kaldırıldı. Gerekçe: {reason}", currentUser.IpAddress), ct);

    private ScoreAdjustment New(Guid resultId, AdjustmentKind kind, decimal amount, string reason) => new()
    {
        ExamResultId = resultId,
        Kind = kind,
        Amount = amount,
        Reason = reason,
        CreatedByUserId = currentUser.UserId ?? throw new UnauthorizedException()
    };

    private static void ValidateAmount(decimal amount)
    {
        if (amount == 0 || Math.Abs(amount) > 100 || decimal.Round(amount, 2) != amount)
            throw new BadRequestException("Ek puan sıfırdan farklı, en fazla 100 ve en fazla 2 ondalık olmalı.");
    }
}
