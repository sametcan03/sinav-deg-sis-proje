using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <summary>
/// Dönem değerlendirmesi. Her sınav türünün (vize, final, bütünleme) en son sınavı kullanılır.
/// Ağırlıklı not = vize × vize ağırlığı + (bütünlemeye girdiyse bütünleme, yoksa final) × kalan ağırlık.
/// Final/bütünlemeye girmeyen ya da bu sınavdan en düşük puanın altında kalan öğrenci FF alır.
/// Puanlar sınavın toplam puanından 100'e ölçeklenir.
/// </summary>
public class TermReportService(IAppDbContext db, CourseScope scope, GradingPolicy policy, ReportService reports)
{
    public async Task<TermReportDto> BuildAsync(Guid courseId, CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        var course = await visible.Where(c => c.Id == courseId)
                .Select(c => new
                {
                    c.Id, c.Code, c.Name, c.AcademicYear, c.Term, c.MidtermWeight,
                    Department = c.Department.Name, Faculty = c.Department.Faculty.Name
                })
                .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Ders bulunamadı.");

        var exams = (await db.Exams.AsNoTracking()
                .Where(e => e.CourseId == courseId)
                .OrderByDescending(e => e.ExamDate).ThenByDescending(e => e.CreatedAt)
                .ToListAsync(ct))
            .GroupBy(e => e.Type)
            .ToDictionary(g => g.Key, g => g.First());
        var ids = exams.Values.Select(e => e.Id).ToList();

        var results = await db.ExamResults.AsNoTracking()
            .Where(r => ids.Contains(r.ExamId))
            .Select(r => new { r.ExamId, r.StudentId, r.Student.StudentNo, r.Student.FullName, r.Attendance, Score = r.FinalScore ?? r.RawScore })
            .ToListAsync(ct);

        // 100 üzerinden puan; sınava girmediyse null.
        Dictionary<Guid, decimal?> ScoresOf(ExamType type)
        {
            if (!exams.TryGetValue(type, out var exam))
                return [];
            return results.Where(r => r.ExamId == exam.Id).ToDictionary(r => r.StudentId,
                r => r.Attendance == AttendanceStatus.Present && r.Score is { } s
                    ? (decimal?)decimal.Round(exam.MaxScore == 100 ? s : s * 100 / exam.MaxScore, 2)
                    : null);
        }

        var midterms = ScoresOf(ExamType.Midterm);
        var finals = ScoresOf(ExamType.Final);
        var makeups = ScoresOf(ExamType.Makeup);
        var midWeight = course.MidtermWeight;

        var students = results.GroupBy(r => r.StudentId)
            .Select(g => g.First())
            .OrderBy(s => s.StudentNo)
            .Select(s =>
            {
                var mid = midterms.GetValueOrDefault(s.StudentId);
                var fin = finals.GetValueOrDefault(s.StudentId);
                var mak = makeups.GetValueOrDefault(s.StudentId);
                var (used, final) = mak is not null ? ("Makeup", mak) : fin is not null ? ("Final", fin) : ((string?)null, (decimal?)null);
                var weighted = decimal.Round(((mid ?? 0) * midWeight + (final ?? 0) * (100 - midWeight)) / 100, 2);

                string letter;
                string? note = null;
                if (final is null)
                {
                    letter = policy.Bands[^1].Letter;
                    note = "Final ya da bütünleme sınavına girmedi.";
                }
                else if (final < policy.MinFinalScore)
                {
                    letter = policy.Bands[^1].Letter;
                    note = $"Final/bütünleme puanı {policy.MinFinalScore:0.##} altında.";
                }
                else
                    letter = policy.Letter(weighted);

                return new TermStudentDto(s.StudentId, s.StudentNo, s.FullName,
                    mid, mid is { } m ? policy.Letter(m) : null,
                    fin, fin is { } f ? policy.Letter(f) : null,
                    mak, mak is { } k ? policy.Letter(k) : null,
                    used, weighted, letter, policy.IsPassingLetter(letter), note);
            })
            .ToList();

        var examStats = new List<TermExamDto>();
        var outcomes = new List<TermOutcomeDto>();
        foreach (var type in new[] { ExamType.Midterm, ExamType.Final, ExamType.Makeup })
        {
            if (!exams.TryGetValue(type, out var exam))
                continue;
            var rows = results.Where(r => r.ExamId == exam.Id).ToList();
            var scores = rows.Where(r => r.Attendance == AttendanceStatus.Present && r.Score is not null)
                .Select(r => r.Score!.Value).ToList();
            var (mean, min, max, median, std) = Stats(scores);
            var threshold = exam.MaxScore * policy.PassingScore / 100;
            examStats.Add(new TermExamDto(exam.Id, type.ToString(), exam.Name, exam.ExamDate, exam.Format.ToString(),
                exam.MaxScore, scores.Count, rows.Count - scores.Count, mean, min, max, median, std,
                Pct(scores.Count(s => s >= threshold), scores.Count)));

            var report = await reports.BuildAsync(exam.Id, ct);
            outcomes.AddRange(report.Outcomes.Select(o => new TermOutcomeDto(type.ToString(), o.Code, o.Description, o.SuccessRate, o.Level)));
        }

        var weightedScores = students.Select(s => s.Weighted).ToList();
        var (wMean, wMin, wMax, wMedian, wStd) = Stats(weightedScores);
        var passed = students.Count(s => s.Passed);
        var summary = new TermSummaryDto(students.Count, wMean, wMin, wMax, wMedian, wStd,
            passed, students.Count - passed, Pct(passed, students.Count), policy.MinFinalScore);

        var letters = policy.Bands.Select(b => new LetterCountDto(b.Letter, students.Count(s => s.Letter == b.Letter))).ToList();
        var histogram = Enumerable.Range(0, 10).Select(i => new HistogramBinDto(i * 10, i == 9 ? 100 : (i + 1) * 10,
            weightedScores.Count(s => s >= i * 10 && (i == 9 ? s <= 100 : s < (i + 1) * 10)))).ToList();

        var warnings = new List<string>();
        if (!exams.ContainsKey(ExamType.Midterm))
            warnings.Add("Derste vize sınavı yok; vize puanı 0 sayıldı.");
        if (!exams.ContainsKey(ExamType.Final))
            warnings.Add("Derste final sınavı yok; harf notları kesinleşmedi.");
        if (students.Count == 0)
            warnings.Add("Henüz sonuç yok.");

        return new TermReportDto(
            new TermCourseDto(course.Id, course.Code, course.Name, course.AcademicYear, course.Term.ToString(),
                course.Department, course.Faculty, midWeight, 100 - midWeight),
            examStats, summary, students, letters, histogram, outcomes, warnings);
    }

    private static (decimal Mean, decimal Min, decimal Max, decimal Median, decimal StdDev) Stats(List<decimal> values)
    {
        if (values.Count == 0)
            return (0, 0, 0, 0, 0);
        var sorted = values.Order().ToList();
        var mean = sorted.Average();
        var median = sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
        var std = (decimal)Math.Sqrt(sorted.Average(v => Math.Pow((double)(v - mean), 2)));
        return (decimal.Round(mean, 2), sorted[0], sorted[^1], decimal.Round(median, 2), decimal.Round(std, 2));
    }

    private static decimal Pct(int part, int total) => total == 0 ? 0 : decimal.Round(part * 100m / total, 1);
}
