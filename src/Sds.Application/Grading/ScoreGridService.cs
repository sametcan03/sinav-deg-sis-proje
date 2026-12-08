using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>Açık uçlu puan tablosu: sorular ve öğrenci satırları.</summary>
public record ScoreGridDto(
    Guid ExamId, string Format, string Status, bool ReasonRequired,
    List<ScoreGridQuestionDto> Questions, List<ScoreGridRowDto> Rows);

public record ScoreGridQuestionDto(int Number, decimal MaxPoints);

/// <param name="Scores">Açık uçlu soruların puanı (soru sırasıyla); girilmemişse null.</param>
public record ScoreGridRowDto(Guid StudentId, string StudentNo, string FullName, string Attendance,
    List<decimal?> Scores, decimal? Total, int ChangeCount);

public record ScoreChangeDto(Guid Id, string StudentNo, string FullName, int? QuestionNumber, decimal? OldScore, decimal? NewScore,
    string? Reason, string ChangedBy, DateTime ChangedAt);

public class ScoreGridRowRequest
{
    public Guid StudentId { get; init; }

    /// <summary>Açık uçlu soruların puanı (soru sırasıyla); null = girilmedi. Hepsi null: sınava girmedi (açık uçluda).</summary>
    public List<decimal?> Scores { get; init; } = [];
}

public class ScoreGridRequest
{
    public List<ScoreGridRowRequest> Rows { get; init; } = [];

    /// <summary>Girilmiş puanı değiştirme gerekçesi; girilmiş bir puan değişiyorsa zorunlu.</summary>
    public string? Reason { get; init; }
}

/// <summary>
/// 3.4 Açık uçlu puanların ekrandan girilmesi: öğrenci × soru tablosu (açık uçlu sınavda bütün sorular,
/// karma sınavda açık uçlu kısım). İlk giriş serbesttir; girilmiş bir puanın her değişikliği (sınavın durumundan bağımsız)
/// gerekçe ister ve eski/yeni değer, kullanıcı, zaman ve gerekçeyle <see cref="ScoreChange"/> olarak saklanır.
/// </summary>
public class ScoreGridService(IAppDbContext db, ICurrentUser currentUser, ExamAccess access, GradingService grading)
{
    public const int MinReasonLength = 5;

    public async Task<ScoreGridDto> GetAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetVisibleAsync(examId, ct);
        EnsureOpenEnded(exam);
        var questions = await OpenQuestionsAsync(exam, ct);
        var ids = questions.Select(q => q.Id).ToList();

        var results = await db.ExamResults.AsNoTracking().Where(r => r.ExamId == examId)
            .Select(r => new
            {
                r.StudentId, r.Attendance, Score = r.FinalScore ?? r.RawScore,
                Answers = r.Answers.Where(a => ids.Contains(a.ExamQuestionId)).Select(a => new { a.ExamQuestionId, a.Score }).ToList()
            })
            .ToDictionaryAsync(r => r.StudentId, ct);
        var rosterIds = await db.ExamStudents.AsNoTracking().Where(s => s.ExamId == examId).Select(s => s.StudentId).ToListAsync(ct);
        var studentIds = rosterIds.Union(results.Keys).ToList();
        var students = await db.Students.AsNoTracking().Where(s => studentIds.Contains(s.Id))
            .OrderBy(s => s.StudentNo).ToListAsync(ct);
        var changes = await db.ScoreChanges.AsNoTracking().Where(c => c.ExamId == examId)
            .GroupBy(c => c.StudentId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var rows = students.Select(s =>
        {
            var r = results.GetValueOrDefault(s.Id);
            var scores = questions.Select(q => r?.Answers.FirstOrDefault(a => a.ExamQuestionId == q.Id)?.Score).ToList();
            return new ScoreGridRowDto(s.Id, s.StudentNo, s.FullName, (r?.Attendance ?? AttendanceStatus.Absent).ToString(),
                scores, r?.Score, changes.GetValueOrDefault(s.Id));
        }).ToList();

        return new ScoreGridDto(exam.Id, exam.Format.ToString(), exam.Status.ToString(), rows.Any(r => r.Attendance == "Present"),
            questions.Select(q => new ScoreGridQuestionDto(q.Number, q.MaxPoints)).ToList(), rows);
    }

    public async Task<int> SaveAsync(Guid examId, ScoreGridRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureOpenEnded(exam);
        ExamRules.EnsureGradable(exam);
        var userId = currentUser.UserId ?? throw new UnauthorizedException();
        var questions = await OpenQuestionsAsync(exam, ct);
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();

        var studentIds = request.Rows.Select(r => r.StudentId).ToList();
        var allowed = (await db.ExamStudents.Where(s => s.ExamId == examId && studentIds.Contains(s.StudentId)).Select(s => s.StudentId).ToListAsync(ct))
            .Union(await db.ExamResults.Where(r => r.ExamId == examId && studentIds.Contains(r.StudentId)).Select(r => r.StudentId).ToListAsync(ct))
            .ToHashSet();
        var results = await db.ExamResults.Include(r => r.Answers)
            .Where(r => r.ExamId == examId && studentIds.Contains(r.StudentId)).ToDictionaryAsync(r => r.StudentId, ct);

        // 1) Doğrulama ve değişikliklerin listesi (veriye dokunmadan).
        var changes = new List<ScoreChange>();
        foreach (var row in request.Rows)
        {
            if (!allowed.Contains(row.StudentId))
                throw new NotFoundException("Öğrenci bu sınavın listesinde değil.");
            if (row.Scores.Count != questions.Count)
                throw new BadRequestException($"Her satırda {questions.Count} açık uçlu sorunun puanı olmalı.");
            results.TryGetValue(row.StudentId, out var result);
            var answers = result?.Answers.ToDictionary(a => a.ExamQuestionId) ?? [];
            for (var i = 0; i < questions.Count; i++)
            {
                var q = questions[i];
                var value = row.Scores[i];
                if (value is { } v && (v < 0 || v > q.MaxPoints || decimal.Round(v, 2) != v))
                    throw new BadRequestException($"{q.Number}. soru 0 ile {q.MaxPoints:0.##} arasında, en fazla 2 ondalık olmalı.");
                var old = answers.GetValueOrDefault(q.Id)?.Score;
                if (old is not null && old != value)
                    changes.Add(Change(examId, row.StudentId, q.Number, old, value, reason, userId));
            }
            // Açık uçlu sınavda yalnız toplamı girilmiş (Excel'den SINAVNOTU) öğrenci: toplamın değişmesi de değişikliktir.
            if (exam.Format == ExamFormat.OpenEnded && result is { Attendance: AttendanceStatus.Present, RawScore: { } total }
                && questions.All(q => !answers.ContainsKey(q.Id)))
            {
                var entered = row.Scores.Where(x => x is not null).ToList();
                decimal? next = entered.Count == 0 ? null : decimal.Round(entered.Sum(x => x!.Value), 2);
                if (next != total)
                    changes.Add(Change(examId, row.StudentId, null, total, next, reason, userId));
            }
        }

        // 2) Girilmiş bir puan değişiyorsa gerekçe zorunlu (ilk giriş gerekçe istemez).
        EnsureReason(changes.Count, reason);

        // 3) Uygulama.
        foreach (var row in request.Rows)
        {
            if (!results.TryGetValue(row.StudentId, out var result))
            {
                result = new ExamResult { ExamId = examId, StudentId = row.StudentId };
                db.ExamResults.Add(result);
                results[row.StudentId] = result;
            }
            for (var i = 0; i < questions.Count; i++)
            {
                var q = questions[i];
                var value = row.Scores[i];
                var answer = result.Answers.FirstOrDefault(a => a.ExamQuestionId == q.Id);
                if (answer?.Score == value)
                    continue;
                if (value is null)
                {
                    if (answer is null)
                        continue;
                    db.ExamAnswers.Remove(answer);
                    result.Answers.Remove(answer);
                }
                else if (answer is null)
                    result.Answers.Add(new ExamAnswer { ExamResultId = result.Id, ExamQuestionId = q.Id, Score = value.Value });
                else
                    answer.Score = value.Value;
            }

            // Açık uçlu sınavda toplam soru puanlarından; hiç puan yoksa girmedi. Karmada toplamı puanlama hesaplar.
            if (exam.Format == ExamFormat.OpenEnded)
            {
                var entered = row.Scores.Where(x => x is not null).ToList();
                result.Attendance = entered.Count == 0 ? AttendanceStatus.Absent : AttendanceStatus.Present;
                result.RawScore = entered.Count == 0 ? null : decimal.Round(entered.Sum(x => x!.Value), 2);
                if (entered.Count == 0)
                    result.FinalScore = null;
            }
        }

        db.ScoreChanges.AddRange(changes);
        await db.SaveChangesAsync(ct);
        await grading.GradeAsync(exam, ct);
        return changes.Count;
    }

    /// <summary>Girilmiş puanın değişmesi gerekçesiz kabul edilmez (yönerge: her değişiklikte gerekçe saklanır).</summary>
    public static void EnsureReason(int changeCount, string? reason)
    {
        if (changeCount > 0 && (reason is null || reason.Trim().Length < MinReasonLength))
            throw new BadRequestException(
                $"{changeCount} girilmiş puan değişiyor; değişikliğin gerekçesini yazın (en az {MinReasonLength} karakter).", "Reason");
    }

    public static ScoreChange Change(Guid examId, Guid studentId, int? question, decimal? old, decimal? value, string? reason, Guid userId) => new()
    {
        ExamId = examId, StudentId = studentId, QuestionNumber = question, OldScore = old, NewScore = value,
        Reason = reason?.Trim(), ChangedByUserId = userId
    };

    public async Task<List<ScoreChangeDto>> HistoryAsync(Guid examId, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        return await db.ScoreChanges.AsNoTracking().Where(c => c.ExamId == examId)
            .OrderByDescending(c => c.CreatedAt)
            .Join(db.Users, c => c.ChangedByUserId, u => u.Id, (c, u) => new ScoreChangeDto(c.Id,
                c.Student.StudentNo, c.Student.FullName, c.QuestionNumber, c.OldScore, c.NewScore, c.Reason, u.FullName, c.CreatedAt))
            .ToListAsync(ct);
    }

    private async Task<List<ExamQuestion>> OpenQuestionsAsync(Exam exam, CancellationToken ct) =>
        (await db.ExamQuestions.Where(q => q.ExamId == exam.Id).OrderBy(q => q.Number).ToListAsync(ct))
        .Where(q => ExamRules.IsOpenQuestion(exam, q.Number)).ToList();

    private static void EnsureOpenEnded(Exam exam)
    {
        if (!ExamRules.HasOpenEnded(exam))
            throw new BadRequestException("Puan tablosu yalnızca açık uçlu ve karma sınavlarda kullanılır.");
    }
}
