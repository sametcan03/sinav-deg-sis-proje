using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Core.Entities;

namespace Sds.Application.Improvements;

/// <summary>Yapay zekânın yapılandırılmış önerisi: eylem, gerekçe, dayandığı çıktı, sorular ve oran.</summary>
public record AiSuggestion(string Action, string Rationale, string? OutcomeCode, List<int> QuestionNumbers, decimal? CitedRate);

public record ImprovementDto(Guid Id, string Source, string Status, string Text, string? OriginalText, string? Rationale,
    string? OutcomeCode, List<int> QuestionNumbers, decimal? CitedRate, decimal? BaselineRate, bool Consistent,
    string? VerificationNote, string? DecisionNote, string? DecidedBy, DateTime? DecidedAt, string? AiModel, DateTime CreatedAt);

public class ImprovementDecisionRequest
{
    /// <summary>Accept, Edit ya da Reject.</summary>
    [Required]
    public string Decision { get; init; } = "";

    /// <summary>Düzenlemede yeni metin.</summary>
    [StringLength(2000)]
    public string? Text { get; init; }

    [StringLength(2000)]
    public string? Note { get; init; }
}

public class OwnEvaluationRequest
{
    [Required, StringLength(2000, MinimumLength = 5)]
    public string Text { get; init; } = "";

    [StringLength(2000)]
    public string? Rationale { get; init; }

    /// <summary>İlgili çıktı (ÖÇ numarası); isteğe bağlı.</summary>
    public int? OutcomeNumber { get; init; }

    public List<int>? QuestionNumbers { get; init; }
}

/// <summary>
/// 6.1 İyileştirme önerisi akışı (kabul 8). Yapay zekâ önerileri sınav istatistikleriyle doğrulanır (<see cref="Verify"/>):
/// çıktı ve sorular raporda olmalı, belirtilen oran ölçülen orana ±1 puan yakın olmalı, soru o çıktıya bağlı olmalı.
/// Tutarsız öneri işaretlenir ve olduğu gibi kabul edilemez. Öğretim elemanı kabul eder, düzenler, reddeder ya da kendi
/// değerlendirmesini yazar; her karar kişi ve zamanla saklanır.
/// </summary>
public class ImprovementService(IAppDbContext db, ICurrentUser currentUser, ExamAccess access, ReportService reports)
{
    public const decimal Tolerance = 1.0m;

    /// <summary>Öneriyi rapordaki sayılarla karşılaştırır: (tutarlı mı, ölçülen oran, not).</summary>
    public static (bool Consistent, decimal? Actual, string? Note) Verify(ExamReportDto report, AiSuggestion s)
    {
        var notes = new List<string>();
        decimal? actual = null;
        OutcomeStatDto? outcome = null;
        if (s.OutcomeCode is { Length: > 0 } code)
        {
            outcome = report.Outcomes.FirstOrDefault(o => string.Equals(o.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
            if (outcome is null)
                notes.Add($"{code} raporda yok.");
            else
                actual = outcome.SuccessRate;
        }
        foreach (var n in s.QuestionNumbers)
        {
            var q = report.Questions.FirstOrDefault(x => x.Number == n);
            if (q is null)
                notes.Add($"{n}. soru sınavda yok.");
            else if (q.Canceled)
                notes.Add($"{n}. soru iptal edildi.");
            else if (outcome is not null && !outcome.QuestionNumbers.Contains(n))
                notes.Add($"{n}. soru {outcome.Code} çıktısına bağlı değil.");
        }
        if (outcome is null && s.QuestionNumbers.Count > 0)
            actual = report.Questions.FirstOrDefault(x => x.Number == s.QuestionNumbers[0]) is { Canceled: false } first ? first.CorrectRate : null;
        if (s.OutcomeCode is null && s.QuestionNumbers.Count == 0)
            notes.Add("Öneri hiçbir çıktı ya da soruya dayanmıyor.");
        if (s.CitedRate is { } cited)
        {
            if (actual is null)
                notes.Add($"Belirtilen %{cited:0.#} oranı karşılaştırılacak ölçüm yok.");
            else if (Math.Abs(cited - actual.Value) > Tolerance)
                notes.Add($"Belirtilen oran %{cited:0.#}, ölçülen %{actual:0.#}.");
        }
        return (notes.Count == 0, actual, notes.Count == 0 ? null : string.Join(" ", notes));
    }

    /// <summary>Yeni yapay zekâ önerilerini doğrulayıp kaydeder; karara bağlanmamış eski öneriler kaldırılır.</summary>
    internal static async Task ReplaceAiSuggestionsAsync(IAppDbContext db, Exam exam, ExamReportDto report, List<AiSuggestion> suggestions,
        string model, Guid userId, CancellationToken ct)
    {
        db.ImprovementActions.RemoveRange(await db.ImprovementActions
            .Where(a => a.ExamId == exam.Id && a.Source == "Ai" && a.Status == "Proposed").ToListAsync(ct));
        foreach (var s in suggestions)
        {
            var (ok, actual, note) = Verify(report, s);
            db.ImprovementActions.Add(new ImprovementAction
            {
                ExamId = exam.Id, CourseId = exam.CourseId, Source = "Ai", Status = "Proposed",
                Text = Clip(s.Action, 2000)!, Rationale = Clip(s.Rationale, 2000), OutcomeNumber = ParseCode(s.OutcomeCode),
                QuestionNumbers = string.Join(",", s.QuestionNumbers.Distinct()), CitedRate = s.CitedRate, BaselineRate = actual,
                Consistent = ok, VerificationNote = Clip(note, 1000), AiModel = model, CreatedByUserId = userId
            });
        }
    }

    public async Task<List<ImprovementDto>> ListAsync(Guid examId, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        return await QueryAsync(db.ImprovementActions.Where(a => a.ExamId == examId), ct);
    }

    public async Task<ImprovementDto> DecideAsync(Guid examId, Guid id, ImprovementDecisionRequest request, CancellationToken ct)
    {
        await EnsureEditableAsync(examId, ct);
        var action = await db.ImprovementActions.FirstOrDefaultAsync(a => a.Id == id && a.ExamId == examId, ct)
            ?? throw new NotFoundException("Öneri bulunamadı.");
        if (action.Source != "Ai")
            throw new BadRequestException("Kendi değerlendirmeniz için karar verilmez.");
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        switch (request.Decision)
        {
            case "Accept":
                if (!action.Consistent)
                    throw new BadRequestException("Sayısal analizle tutarsız öneri olduğu gibi kabul edilemez; düzenleyin ya da reddedin.");
                action.Status = "Accepted";
                break;
            case "Edit":
                if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Trim().Length < 5)
                    throw new BadRequestException("Düzenlenen öneri metni yazılmalı.", "Text");
                action.OriginalText ??= action.Text;
                action.Text = request.Text.Trim();
                action.Status = "Edited";
                break;
            case "Reject":
                action.Status = "Rejected";
                break;
            default:
                throw new BadRequestException("Karar Accept, Edit ya da Reject olmalı.");
        }
        action.DecisionNote = note;
        action.DecidedByUserId = currentUser.UserId;
        action.DecidedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await QueryAsync(db.ImprovementActions.Where(a => a.Id == id), ct)).Single();
    }

    /// <summary>Öğretim elemanının kendi değerlendirmesi; ilgili çıktının o anki başarısı kaydedilir.</summary>
    public async Task<ImprovementDto> AddOwnAsync(Guid examId, OwnEvaluationRequest request, CancellationToken ct)
    {
        var exam = await EnsureEditableAsync(examId, ct);
        var report = await reports.BuildAsync(examId, ct);
        var suggestion = new AiSuggestion(request.Text, request.Rationale ?? "",
            request.OutcomeNumber is { } n ? OutcomeService.Code(n) : null, request.QuestionNumbers ?? [], null);
        var (_, actual, note) = Verify(report, suggestion);
        if (note is not null && (note.Contains("raporda yok") || note.Contains("sınavda yok")))
            throw new BadRequestException(note);
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var action = new ImprovementAction
        {
            ExamId = examId, CourseId = exam.CourseId, Source = "Instructor", Status = "Own", Text = request.Text.Trim(),
            Rationale = Clip(request.Rationale, 2000), OutcomeNumber = request.OutcomeNumber,
            QuestionNumbers = string.Join(",", (request.QuestionNumbers ?? []).Distinct()), BaselineRate = actual,
            Consistent = true, CreatedByUserId = userId, DecidedByUserId = userId, DecidedAt = DateTime.UtcNow
        };
        db.ImprovementActions.Add(action);
        await db.SaveChangesAsync(ct);
        return (await QueryAsync(db.ImprovementActions.Where(a => a.Id == action.Id), ct)).Single();
    }

    private async Task<Exam> EnsureEditableAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        if (exam.Status == Core.Enums.ExamStatus.Archived)
            throw new ConflictException("Arşivlenmiş sınavda değişiklik yapılamaz.");
        return exam;
    }

    internal async Task<List<ImprovementDto>> QueryAsync(IQueryable<ImprovementAction> query, CancellationToken ct)
    {
        var rows = await query.AsNoTracking().OrderBy(a => a.Source).ThenBy(a => a.CreatedAt)
            .GroupJoin(db.Users, a => a.DecidedByUserId, u => u.Id, (a, us) => new { a, us })
            .SelectMany(x => x.us.DefaultIfEmpty(), (x, u) => new { x.a, DecidedBy = u == null ? null : u.FullName })
            .ToListAsync(ct);
        return rows.Select(r => ToDto(r.a, r.DecidedBy)).ToList();
    }

    internal static ImprovementDto ToDto(ImprovementAction a, string? decidedBy) => new(a.Id, a.Source, a.Status, a.Text, a.OriginalText,
        a.Rationale, a.OutcomeNumber is { } n ? OutcomeService.Code(n) : null,
        a.QuestionNumbers.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList(), a.CitedRate, a.BaselineRate,
        a.Consistent, a.VerificationNote, a.DecisionNote, decidedBy, a.DecidedAt, a.AiModel, a.CreatedAt);

    internal static int? ParseCode(string? code)
    {
        var digits = new string((code ?? "").Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out var n) ? n : null;
    }

    private static string? Clip(string? s, int max) => s is null ? null : s.Length > max ? s[..max] : s;
}
