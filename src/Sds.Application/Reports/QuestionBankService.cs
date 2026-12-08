using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <param name="CorrectRate">O sınavdaki doğru oranı (açık uçluda başarı oranı).</param>
public record QuestionUsageDto(Guid ExamId, string TermLabel, string ExamName, int Number, decimal CorrectRate, int StudentCount);

/// <param name="Key">Normalleştirilmiş metnin kısa özeti (aynı soruyu tanır).</param>
public record BankQuestionDto(string Key, string Text, string? Topic, List<string> OutcomeCodes, List<QuestionUsageDto> Usages,
    decimal? AverageRate);

public record QuestionBankDto(string CourseCode, string CourseName, List<BankQuestionDto> Questions);

/// <summary>
/// 7.4 Soru bankası: aynı bölümün aynı kodlu dersinin bütün dönemlerindeki sınav soruları (metni olanlar).
/// Aynı metin (büyük/küçük harf, boşluk ve noktalama farkı gözetilmez) tekrar kullanılmış sayılır; her kullanımın
/// doğru oranı ve geçmiş ortalaması gösterilir. Yalnız özet değerler; öğrenci bilgisi yoktur.
/// </summary>
public partial class QuestionBankService(IAppDbContext db, CourseScope scope, ReportService reports)
{
    public async Task<QuestionBankDto> BankAsync(Guid courseId, CancellationToken ct)
    {
        var current = await CurrentAsync(courseId, ct);
        var items = await UsagesAsync(current.Code, current.DepartmentId, courseId, ct);
        return new QuestionBankDto(current.Code, current.Name, items
            .OrderByDescending(i => i.Usages.Count).ThenBy(i => i.AverageRate ?? 101).ToList());
    }

    /// <summary>Sınavın sorularından önceki sınavlarda kullanılmış olanların geçmişi (soru numarası → önceki kullanımlar).</summary>
    public async Task<Dictionary<int, List<QuestionUsageDto>>> HistoryForExamAsync(Guid examId, CancellationToken ct)
    {
        var exam = await db.Exams.AsNoTracking().Where(e => e.Id == examId).Select(e => new { e.CourseId }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Sınav bulunamadı.");
        var current = await CurrentAsync(exam.CourseId, ct);
        var items = await UsagesAsync(current.Code, current.DepartmentId, exam.CourseId, ct);
        var result = new Dictionary<int, List<QuestionUsageDto>>();
        foreach (var item in items.Where(i => i.Usages.Count > 1))
            foreach (var mine in item.Usages.Where(u => u.ExamId == examId))
                result[mine.Number] = item.Usages.Where(u => u.ExamId != examId).ToList();
        return result;
    }

    public static string Normalize(string text) =>
        Spaces().Replace(Punctuation().Replace(text.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")), " "), " ").Trim();

    private async Task<(string Code, string Name, Guid DepartmentId)> CurrentAsync(Guid courseId, CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        var c = await visible.Where(c => c.Id == courseId).Select(c => new { c.Code, c.Name, c.DepartmentId }).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Ders bulunamadı.");
        return (c.Code, c.Name, c.DepartmentId);
    }

    /// <param name="courseId">Bankayı açan ders. 7.4 Gizlilik: başka ders/şubenin taslak (sonuçları kesinleşmemiş, belki
    /// henüz yapılmamış) sınavının soruları gösterilmez; kendi dersinin taslakları gösterilir.</param>
    private async Task<List<BankQuestionDto>> UsagesAsync(string code, Guid departmentId, Guid courseId, CancellationToken ct)
    {
        var exams = await db.Exams.AsNoTracking()
            .Where(e => e.Course.Code == code && e.Course.DepartmentId == departmentId
                && (e.CourseId == courseId || e.Status != ExamStatus.Draft))
            .Select(e => new { Exam = e, e.Course.AcademicTerm.Year, e.Course.AcademicTerm.Season })
            .ToListAsync(ct);
        var examIds = exams.Select(e => e.Exam.Id).ToList();
        var questions = await db.ExamQuestions.AsNoTracking()
            .Where(q => examIds.Contains(q.ExamId) && q.Text != null && q.Text != "")
            .Select(q => new { q.ExamId, q.Number, q.Text, q.Topic })
            .ToListAsync(ct);

        // Sınav başına rapor bir kez hesaplanır (soru doğru oranı ve çıktı kodları).
        var stats = new Dictionary<Guid, (Dictionary<int, (decimal Rate, List<string> Codes)> Q, int Students, string Term, string Name)>();
        foreach (var e in exams.Where(x => questions.Any(q => q.ExamId == x.Exam.Id)))
        {
            var report = await reports.BuildForAsync(e.Exam, ct);
            var term = $"{e.Year} {(e.Season switch { Term.Fall => "Güz", Term.Spring => "Bahar", _ => "Yaz" })}";
            stats[e.Exam.Id] = (report.Questions.Where(q => !q.Canceled).ToDictionary(q => q.Number, q => (q.CorrectRate, q.OutcomeCodes)),
                report.Exam.StudentCount, term, e.Exam.Name);
        }

        return questions.GroupBy(q => Normalize(q.Text!))
            .Select(g =>
            {
                var usages = g.Where(q => stats.ContainsKey(q.ExamId) && stats[q.ExamId].Q.ContainsKey(q.Number))
                    .Select(q =>
                    {
                        var s = stats[q.ExamId];
                        return new QuestionUsageDto(q.ExamId, s.Term, s.Name, q.Number, s.Q[q.Number].Rate, s.Students);
                    })
                    .OrderBy(u => u.TermLabel).ToList();
                var withStudents = usages.Where(u => u.StudentCount > 0).ToList();
                var first = g.First();
                var codes = g.SelectMany(q => stats.TryGetValue(q.ExamId, out var s) && s.Q.TryGetValue(q.Number, out var x) ? x.Codes : [])
                    .Distinct().Order().ToList();
                return new BankQuestionDto(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(g.Key)))[..12], first.Text!, g.Select(q => q.Topic).FirstOrDefault(t => t is not null),
                    codes, usages,
                    withStudents.Count == 0 ? null
                        : decimal.Round(withStudents.Sum(u => u.CorrectRate * u.StudentCount) / withStudents.Sum(u => u.StudentCount), 1));
            })
            .ToList();
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Punctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
