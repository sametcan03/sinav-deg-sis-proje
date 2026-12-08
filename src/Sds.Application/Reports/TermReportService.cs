using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <summary>
/// Dönem değerlendirmesi, dersin değerlendirme planına göre (<see cref="AssessmentPlan"/>).
/// Final ve bütünlemede en son yapılan sınav; vize, proje, ödev, uygulama ve kısa sınavda o türdeki bütün sınavların
/// eşit ağırlıklı ortalaması (plandaki adede göre) kullanılır. Bütünleme yalnızca finalin yerine sayılır.
/// Puanlar sınavın toplam puanından 100'e ölçeklenir.
/// </summary>
public class TermReportService(IAppDbContext db, CourseScope scope, GradingRulesService rules, ReportService reports)
{
    public async Task<TermReportDto> BuildAsync(Guid courseId, CancellationToken ct) =>
        await BuildForAsync(await scope.VisibleCoursesAsync(ct), courseId, ct);

    /// <summary>
    /// 5.3 Toplu raporda (dönem Word/Excel) öğrenci kimliği gizlenir: numara ve ad yerine "Ö-001", "Öğrenci 1"
    /// (başarı notuna göre sıralı). Değerler değişmez.
    /// </summary>
    public static TermReportDto Anonymize(TermReportDto report) => report with
    {
        Students = report.Students.OrderByDescending(s => s.Weighted).ThenBy(s => s.StudentNo)
            .Select((s, i) => s with { StudentId = Guid.Empty, StudentNo = ReportService.AnonymousNo(i), FullName = ReportService.AnonymousName(i) })
            .ToList()
    };

    /// <summary>Yetki denetimi çağırana aittir: <paramref name="courses"/> hangi derslerin okunabileceğini belirler.</summary>
    internal async Task<TermReportDto> BuildForAsync(IQueryable<Core.Entities.Course> courses, Guid courseId, CancellationToken ct)
    {
        var course = await courses.Where(c => c.Id == courseId)
                .Select(c => new
                {
                    c.Id, c.Code, c.Name, AcademicYear = c.AcademicTerm.Year, Term = c.AcademicTerm.Season, c.MidtermWeight, c.AssessmentPlan,
                    Department = c.Department.Name, Faculty = c.Department.Faculty.Name
                })
                .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Ders bulunamadı.");
        var policy = await rules.ForCourseAsync(courseId, ct); // dönemin not kuralları sürümü

        var plan = AssessmentPlan.Read(course.AssessmentPlan, course.MidtermWeight);
        var allExams = await db.Exams.AsNoTracking()
            .Where(e => e.CourseId == courseId)
            .OrderByDescending(e => e.ExamDate).ThenByDescending(e => e.CreatedAt)
            .ToListAsync(ct);
        // Tür → kullanılan sınavlar. Final ve bütünlemede en son yapılan; diğer türlerde hepsi (eşit ağırlıkla ortalanır).
        var exams = allExams.GroupBy(e => e.Type).ToDictionary(g => g.Key,
            g => g.Key is ExamType.Final or ExamType.Makeup ? g.Take(1).ToList() : g.Reverse().ToList());
        var counts = plan.ToDictionary(c => c.Type, c => c.Count);
        var ids = exams.Values.SelectMany(e => e).Select(e => e.Id).ToList();

        var results = await db.ExamResults.AsNoTracking()
            .Where(r => ids.Contains(r.ExamId))
            .Select(r => new { r.ExamId, r.StudentId, r.Student.StudentNo, r.Student.FullName, r.Attendance, Score = r.FinalScore ?? r.RawScore })
            .ToListAsync(ct);

        // 100 üzerinden bileşen puanı; o türün hiçbir sınavına girmediyse null. Aynı türden birden çok sınav eşit
        // ağırlıkla ortalanır: bölen max(plandaki adet, yapılan sınav); girmediği ya da henüz yapılmamış sınav 0 sayılır.
        Dictionary<Guid, decimal?> ScoresOf(ExamType type)
        {
            if (!exams.TryGetValue(type, out var list))
                return [];
            var divisor = Math.Max(counts.GetValueOrDefault(type, 1), list.Count);
            decimal? Scaled(Guid examId, decimal max, Guid student) =>
                results.FirstOrDefault(r => r.ExamId == examId && r.StudentId == student) is { Attendance: AttendanceStatus.Present, Score: { } s }
                    ? decimal.Round(max == 100 ? s : s * 100 / max, 2)
                    : null;
            return results.Where(r => list.Any(e => e.Id == r.ExamId)).Select(r => r.StudentId).Distinct()
                .ToDictionary(id => id, id =>
                {
                    var each = list.Select(e => Scaled(e.Id, e.MaxScore, id)).ToList();
                    return each.All(x => x is null) ? null : (decimal?)decimal.Round(each.Sum(x => x ?? 0) / divisor, 2);
                });
        }

        var types = plan.Select(p => p.Type).Append(ExamType.Makeup).Distinct().ToList();
        var scoresByType = types.ToDictionary(t => t, ScoresOf);
        var midterms = scoresByType.GetValueOrDefault(ExamType.Midterm) ?? [];
        var finals = scoresByType.GetValueOrDefault(ExamType.Final) ?? [];
        var makeups = scoresByType[ExamType.Makeup];
        var midWeight = AssessmentPlan.MidtermWeightOf(plan);
        var otherTypes = plan.Select(p => p.Type).Where(t => t is not (ExamType.Midterm or ExamType.Final)).ToList();

        // Devamsızlık / imza eksikliği işaretli öğrenci notundan bağımsız olarak en düşük harfi alır.
        var failures = await db.CourseStudentFailures.AsNoTracking().Where(f => f.CourseId == courseId)
            .ToDictionaryAsync(f => f.StudentId, f => new { f.Kind, f.Note }, ct);

        var students = results.GroupBy(r => r.StudentId)
            .Select(g => g.First())
            .OrderBy(s => s.StudentNo)
            .Select(s =>
            {
                var mid = midterms.GetValueOrDefault(s.StudentId);
                var fin = finals.GetValueOrDefault(s.StudentId);
                var mak = makeups.GetValueOrDefault(s.StudentId);
                var (used, _, weighted, letter, note) = TermGrade.Compute(plan,
                    scoresByType.ToDictionary(kv => kv.Key, kv => kv.Value.GetValueOrDefault(s.StudentId)), policy);
                var others = otherTypes.ToDictionary(t => t.ToString(), t => scoresByType[t].GetValueOrDefault(s.StudentId));
                string? failKind = null;
                if (failures.TryGetValue(s.StudentId, out var fail))
                {
                    failKind = fail.Kind.ToString();
                    letter = policy.Bands[^1].Letter;
                    note = Courses.CourseFailureService.KindText(fail.Kind) + (fail.Kind == CourseFailKind.MissingSignature ? "; dersten kaldı." : ".")
                           + (fail.Note is { } fn ? $" ({fn})" : "");
                }

                return new TermStudentDto(s.StudentId, s.StudentNo, s.FullName,
                    mid, mid is { } m ? policy.Letter(m) : null,
                    fin, fin is { } f ? policy.Letter(f) : null,
                    mak, mak is { } k ? policy.Letter(k) : null,
                    used, weighted, letter, failKind is null && policy.IsPassingLetter(letter), note, others, failKind);
            })
            .ToList();

        var examStats = new List<TermExamDto>();
        var outcomes = new List<TermOutcomeDto>();
        foreach (var (type, exam) in AssessmentPlan.Components.Append(ExamType.Makeup)
                     .SelectMany(t => exams.GetValueOrDefault(t, []).AsEnumerable().Reverse().Select(e => (t, e))))
        {
            var rows = results.Where(r => r.ExamId == exam.Id).ToList();
            var scores = rows.Where(r => r.Attendance == AttendanceStatus.Present && r.Score is not null)
                .Select(r => r.Score!.Value).ToList();
            var (mean, min, max, median, std) = Stats(scores);
            var threshold = exam.MaxScore * policy.PassingScore / 100;
            examStats.Add(new TermExamDto(exam.Id, type.ToString(), exam.Name, exam.ExamDate, exam.Format.ToString(),
                exam.MaxScore, scores.Count, rows.Count - scores.Count, mean, min, max, median, std,
                Pct(scores.Count(s => s >= threshold), scores.Count)));

            var report = await reports.BuildForAsync(exam, ct);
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
        foreach (var c in plan.Where(c => !exams.ContainsKey(c.Type)))
            warnings.Add(c.Type == ExamType.Final
                ? "Derste final sınavı yok; harf notları kesinleşmedi."
                : $"Planda %{c.Weight} ağırlıklı {Ui(c.Type)} bileşeni için sınav yok; puanı 0 sayıldı.");
        foreach (var c in plan.Where(c => exams.TryGetValue(c.Type, out var l) && c.Type != ExamType.Final && l.Count != c.Count))
            warnings.Add(exams[c.Type].Count < c.Count
                ? $"Planda {c.Count} {Ui(c.Type)} var, {exams[c.Type].Count} sınav girildi; girilmeyen {c.Count - exams[c.Type].Count} sınav 0 sayıldı."
                : $"Planda {c.Count} {Ui(c.Type)} var, {exams[c.Type].Count} sınav girildi; hepsinin eşit ağırlıklı ortalaması alındı.");
        if (allExams.Count(e => e.Type == ExamType.Final) > 1)
            warnings.Add("Birden fazla final sınavı var; en son yapılanı kullanıldı.");
        if (allExams.Count(e => e.Type == ExamType.Makeup) > 1)
            warnings.Add("Birden fazla bütünleme sınavı var; en son yapılanı kullanıldı.");
        foreach (var t in exams.Keys.Where(t => t != ExamType.Makeup && plan.All(c => c.Type != t)))
            warnings.Add($"{Ui(t)} bileşeni değerlendirme planında yok; dönem notuna katılmadı.");
        if (students.Count == 0)
            warnings.Add("Henüz sonuç yok.");
        if (failures.Count > 0)
            warnings.Add($"{failures.Count} öğrenci devamsızlık/imza eksikliği nedeniyle kaldı olarak işaretli.");

        return new TermReportDto(
            new TermCourseDto(course.Id, course.Code, course.Name, course.AcademicYear, course.Term.ToString(),
                course.Department, course.Faculty, midWeight, plan.FirstOrDefault(c => c.Type == ExamType.Final)?.Weight ?? 0,
                plan.Select(c => new PlanItemDto(c.Type.ToString(), c.Weight, c.Count)).ToList()),
            examStats, summary, students, letters, histogram, outcomes, warnings, policy.Version);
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

    private static string Ui(ExamType t) => t switch
    {
        ExamType.Midterm => "vize", ExamType.Final => "final", ExamType.Makeup => "bütünleme", ExamType.Project => "proje",
        ExamType.Homework => "ödev", ExamType.Practice => "uygulama", ExamType.Quiz => "kısa sınav", _ => t.ToString()
    };

    private static decimal Pct(int part, int total) => total == 0 ? 0 : decimal.Round(part * 100m / total, 1);
}
