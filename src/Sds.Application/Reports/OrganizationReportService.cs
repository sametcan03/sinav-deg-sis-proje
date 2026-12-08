using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <param name="Missing">Tamamlanmamışsa eksik adımlar.</param>
public record CourseCompletionDto(Guid CourseId, string Code, string Name, string Department, string Instructors,
    int ExamCount, int DraftCount, int StudentCount, decimal WeightedMean, decimal SuccessRate, int WeakOutcomes, int Measures,
    bool Completed, List<string> Missing);

public record DepartmentSummaryDto(Guid DepartmentId, string Name, int CourseCount, int CompletedCount, int StudentCount,
    decimal? AverageSuccessRate, int CoursesWithWeakOutcomes);

/// <param name="Scope">Department (bölüm raporu) ya da Faculty (fakülte raporu).</param>
/// <param name="AcademicYear">6.2 Rapor üst bilgisi: akademik yıl, dönem, bölüm (fakülte raporunda boş) ve fakülte.</param>
public record OrganizationReportDto(string Scope, string Title, string TermLabel, List<DepartmentSummaryDto> Departments,
    List<CourseCompletionDto> Courses, string AcademicYear = "", string Term = "", string? Department = null, string Faculty = "",
    Guid? TermId = null, List<OrgOptionDto>? TermOptions = null, Guid? DepartmentId = null, List<OrgOptionDto>? DepartmentOptions = null);

/// <summary>7.2 Rapor seçicisi: geçmiş dönemler ve (Dekanlık için) fakültenin bölümleri.</summary>
public record OrgOptionDto(Guid Id, string Label);

/// <summary>
/// 7.2 Bölüm ve fakülte raporları, değerlendirmelerin tamamlanma takibi. Bölüm Başkanı kendi bölümünü, Dekanlık
/// kendi fakültesini görür. Bir dersin değerlendirmesi tamamlanmış sayılır: sınavı var, taslakta sınav yok, plandaki
/// her bileşenin sınavı ve sonucu var, çıktı başarısı ölçülmüş ve en az bir değerlendirme (önlem/karar) yazılmış.
/// Yalnız özet değerler gösterilir; öğrenci bilgisi yoktur.
/// </summary>
public class OrganizationReportService(IAppDbContext db, OrgScope org, TermReportService terms)
{
    public async Task<OrganizationReportDto> DepartmentAsync(Guid? departmentId, Guid? termId, CancellationToken ct)
    {
        var me = await org.MeAsync(ct);
        var id = departmentId ?? me.DepartmentId ?? throw new BadRequestException("Bölüm belirtilmeli.");
        if (!await org.IsHeadOfAsync(id, ct) && !(org.IsDean && await org.IsDeanOfAsync(await org.FacultyOfDepartmentAsync(id, ct), ct)))
            throw new ForbiddenException("Bölüm raporunu yalnız bölümün Bölüm Başkanlığı ve fakültenin Dekanlığı görür.");
        var dept = await db.Departments.AsNoTracking().Where(d => d.Id == id)
            .Select(d => new { d.Name, d.FacultyId, Faculty = d.Faculty.Name }).FirstAsync(ct);
        var term = await TermAsync(dept.FacultyId, termId, ct);
        var courses = await BuildCoursesAsync(db.Courses.Where(c => c.DepartmentId == id && c.AcademicTermId == term.Id), ct);
        var departments = org.IsDean && await org.IsDeanOfAsync(dept.FacultyId, ct)
            ? await db.Departments.AsNoTracking().Where(d => d.FacultyId == dept.FacultyId).OrderBy(d => d.Name)
                .Select(d => new OrgOptionDto(d.Id, d.Name)).ToListAsync(ct)
            : [new OrgOptionDto(id, dept.Name)];
        return new OrganizationReportDto("Department", $"{dept.Name} Bölüm Raporu", term.Label, Summaries(courses), courses,
            term.Year, term.Season, dept.Name, dept.Faculty, term.Id, term.Options, id, departments);
    }

    public async Task<OrganizationReportDto> FacultyAsync(Guid? termId, CancellationToken ct)
    {
        var facultyId = await org.RequireDeanFacultyAsync(ct);
        var name = await db.Faculties.AsNoTracking().Where(f => f.Id == facultyId).Select(f => f.Name).FirstAsync(ct);
        var term = await TermAsync(facultyId, termId, ct);
        var courses = await BuildCoursesAsync(db.Courses.Where(c => c.Department.FacultyId == facultyId && c.AcademicTermId == term.Id), ct);
        return new OrganizationReportDto("Faculty", $"{name} Fakülte Raporu", term.Label, Summaries(courses), courses,
            term.Year, term.Season, null, name, term.Id, term.Options);
    }

    private async Task<(Guid Id, string Label, string Year, string Season, List<OrgOptionDto> Options)> TermAsync(Guid facultyId, Guid? termId, CancellationToken ct)
    {
        var terms = await db.AcademicTerms.AsNoTracking().Where(t => t.FacultyId == facultyId)
            .Select(t => new { t.Id, t.Year, t.Season, t.Status }).ToListAsync(ct);
        var term = termId is { } tid ? terms.FirstOrDefault(t => t.Id == tid)
            : terms.Where(t => t.Status == TermStatus.Open).OrderByDescending(t => t.Year).ThenByDescending(t => t.Season).FirstOrDefault()
              ?? terms.OrderByDescending(t => t.Year).ThenByDescending(t => t.Season).FirstOrDefault();
        if (term is null)
            throw new NotFoundException("Fakültenin akademik dönemi yok.");
        var season = ReportFormat.Season(term.Season.ToString());
        var options = terms.OrderByDescending(t => t.Year).ThenByDescending(t => t.Season)
            .Select(t => new OrgOptionDto(t.Id, $"{t.Year} {ReportFormat.Season(t.Season.ToString())}")).ToList();
        return (term.Id, $"{term.Year} {season}", term.Year, season, options);
    }

    private async Task<List<CourseCompletionDto>> BuildCoursesAsync(IQueryable<Core.Entities.Course> query, CancellationToken ct)
    {
        var courses = await query.AsNoTracking().OrderBy(c => c.Code)
            .Select(c => new { c.Id, c.Code, c.Name, Department = c.Department.Name }).ToListAsync(ct);
        var ids = courses.Select(c => c.Id).ToList();
        var instructors = (await db.CourseInstructors.AsNoTracking().Where(i => ids.Contains(i.CourseId))
                .Join(db.Users, i => i.UserId, u => u.Id, (i, u) => new { i.CourseId, i.Role, u.FullName }).ToListAsync(ct))
            .ToLookup(i => i.CourseId);
        var exams = (await db.Exams.AsNoTracking().Where(e => ids.Contains(e.CourseId)).Select(e => new { e.CourseId, e.Status }).ToListAsync(ct))
            .ToLookup(e => e.CourseId);
        var measures = (await db.ImprovementActions.AsNoTracking()
                .Where(a => ids.Contains(a.CourseId) && (a.Status == "Accepted" || a.Status == "Edited" || a.Status == "Own"))
                .GroupBy(a => a.CourseId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct))
            .ToDictionary(x => x.Key, x => x.Count);

        var result = new List<CourseCompletionDto>();
        foreach (var c in courses)
        {
            var report = await terms.BuildForAsync(db.Courses.AsNoTracking(), c.Id, ct);
            var courseExams = exams[c.Id].ToList();
            var drafts = courseExams.Count(e => e.Status == ExamStatus.Draft);
            var weak = report.Outcomes.Where(o => o.Level == "Yetersiz").Select(o => o.Code).Distinct().Count();
            var missing = new List<string>();
            if (courseExams.Count == 0)
                missing.Add("Sınav yok");
            if (drafts > 0)
                missing.Add($"{drafts} sınav taslakta");
            missing.AddRange(report.Warnings.Where(w => w.Contains("sınav yok") || w.Contains("final sınavı yok")));
            if (courseExams.Count > 0 && report.Summary.StudentCount == 0)
                missing.Add("Sonuç yok");
            if (courseExams.Count > 0 && report.Outcomes.All(o => o.SuccessRate is null))
                missing.Add("Çıktı başarısı ölçülmedi (eşleştirme yok)");
            var m = measures.GetValueOrDefault(c.Id);
            if (m == 0)
                missing.Add("Değerlendirme/önlem yazılmadı");
            result.Add(new CourseCompletionDto(c.Id, c.Code, c.Name, c.Department,
                string.Join(", ", instructors[c.Id].OrderBy(i => i.Role).Select(i => i.FullName)),
                courseExams.Count, drafts, report.Summary.StudentCount, report.Summary.WeightedMean, report.Summary.SuccessRate,
                weak, m, missing.Count == 0, missing.Distinct().ToList()));
        }
        return result;
    }

    private List<DepartmentSummaryDto> Summaries(List<CourseCompletionDto> courses) => courses
        .GroupBy(c => c.Department)
        .Select(g => new DepartmentSummaryDto(Guid.Empty, g.Key, g.Count(), g.Count(c => c.Completed), g.Sum(c => c.StudentCount),
            g.Any(c => c.StudentCount > 0) ? decimal.Round(g.Where(c => c.StudentCount > 0).Average(c => c.SuccessRate), 1) : null,
            g.Count(c => c.WeakOutcomes > 0)))
        .OrderBy(d => d.Name).ToList();
}
