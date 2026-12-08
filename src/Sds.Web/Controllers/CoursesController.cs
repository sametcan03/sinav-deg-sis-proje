using Sds.Application.Common;
using Sds.Application.Abstractions;
using Sds.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Organization;
using Sds.Application.Outcomes;
using Sds.Application.Terms;
using Sds.Application.Users;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Dersler: herkes kendi kapsamındaki dersleri görür; ders tanımlama ve öğretim elemanı atama bölümün Bölüm Başkanlığındadır.</summary>
public class CoursesController(
    CourseService courses, CourseScope scope, OutcomeService outcomes, ExamService exams,
    IServiceProvider services) : Controller
{
    public async Task<IActionResult> Index(string? search, CancellationToken ct)
    {
        var list = await courses.ListAsync(ct);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            list = list.Where(c => c.Code.Contains(s, StringComparison.CurrentCultureIgnoreCase)
                                   || c.Name.Contains(s, StringComparison.CurrentCultureIgnoreCase)).ToList();
        }
        ViewData["Search"] = search;
        return View(list);
    }

    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var course = await courses.GetAsync(id, ct);
        var canManage = await scope.CanManageAsync(id, ct);
        var open = course.TermStatus == nameof(TermStatus.Open);
        var canAdminister = open && await scope.CanAdministerAsync(id, ct);
        var isResponsible = open && await scope.IsResponsibleAsync(id, ct);
        var instructors = canAdminister || isResponsible ? await courses.AssignableInstructorsAsync(id, ct) : [];
        var completed = await exams.CompletedTypesAsync(id, ct);
        var blockers = Enum.GetValues<ExamType>()
            .Select(t => (t, ExamService.OrderBlocker(t, completed)))
            .Where(x => x.Item2 is not null)
            .ToDictionary(x => x.t.ToString(), x => x.Item2!);
        return View(new CourseDetailsViewModel(course, canManage, canAdminister, isResponsible,
            await outcomes.ListAsync(id, ct), await exams.ListAsync(id, ct), instructors, blockers,
            (await services.GetRequiredService<TermComparisonService>().CompareAsync(id, ct)).Terms));
    }

    // ---------- Dönem değerlendirmesi ----------

    /// <summary>Soru bankası (7.4).</summary>
    public async Task<IActionResult> Bank(Guid id, CancellationToken ct) =>
        View(await services.GetRequiredService<QuestionBankService>().BankAsync(id, ct));

    /// <summary>Önceki dönemlerle karşılaştırma (5.4).</summary>
    public async Task<IActionResult> Compare(Guid id, Guid? termId, CancellationToken ct) =>
        View(await services.GetRequiredService<TermComparisonService>().CompareAsync(id, ct, termId));

    public async Task<IActionResult> Term(Guid id, CancellationToken ct)
    {
        var report = await services.GetRequiredService<TermReportService>().BuildAsync(id, ct);
        // Kapalı dönemde de sorumlu kalır; düzenleme yalnızca yönetebildiği (açık dönem) derste gösterilir.
        var canEdit = await scope.CanManageAsync(id, ct) && await scope.IsResponsibleAsync(id, ct);
        var failures = await services.GetRequiredService<CourseFailureService>().ListAsync(id, ct);
        return View(new TermPageViewModel(report, canEdit, failures));
    }

    // ---------- Devamsızlık / imza eksikliği ----------

    [HttpPost]
    public async Task<IActionResult> MarkFailure(Guid id, CourseFailureRequest request, CancellationToken ct)
    {
        var item = await services.GetRequiredService<CourseFailureService>().MarkAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, $"{item.StudentNo} {item.FullName}: {item.KindText} olarak işaretlendi.");
        return RedirectToAction(nameof(Term), new { id });
    }

    /// <summary>Toplu işaretleme: her satırda bir öğrenci numarası (virgül/boşlukla da ayrılabilir).</summary>
    [HttpPost]
    public async Task<IActionResult> ImportFailures(Guid id, string? numbers, CourseFailKind kind, string? note, CancellationToken ct)
    {
        var list = (numbers ?? "").Split(['\n', '\r', ',', ';', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Distinct().Select(n => new CourseFailureRequest { StudentNo = n, Kind = kind, Note = note }).ToList();
        if (list.Count == 0)
            throw new BadRequestException("En az bir öğrenci numarası yazın.", "numbers");
        var result = await services.GetRequiredService<CourseFailureService>().ImportAsync(id, new CourseFailureImportRequest { Items = list }, ct);
        TempData.Flash(result.NotFound.Count == 0 ? FlashKind.Success : FlashKind.Info,
            $"{result.Marked} öğrenci işaretlendi." + (result.NotFound.Count > 0 ? $" Derste bulunamayan: {string.Join(", ", result.NotFound)}." : ""));
        return RedirectToAction(nameof(Term), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> RemoveFailure(Guid id, Guid failureId, CancellationToken ct)
    {
        await services.GetRequiredService<CourseFailureService>().RemoveAsync(id, failureId, ct);
        TempData.Flash(FlashKind.Success, "Kalma işareti kaldırıldı; öğrencinin harfi notuna göre hesaplanır.");
        return RedirectToAction(nameof(Term), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Weights(Guid id, int midtermWeight, CancellationToken ct)
    {
        if (midtermWeight is < 0 or > 100)
            throw new BadRequestException("Vize ağırlığı 0 ile 100 arasında olmalı.", "midtermWeight");
        await courses.SetMidtermWeightAsync(id, new CourseWeightRequest { MidtermWeight = midtermWeight }, ct);
        TempData.Flash(FlashKind.Success, $"Sınav ağırlığı: vize %{midtermWeight}, final %{100 - midtermWeight}.");
        return RedirectToAction(nameof(Term), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Plan(Guid id, Dictionary<string, int> weights, Dictionary<string, int>? counts, CancellationToken ct)
    {
        var course = await courses.SetAssessmentPlanAsync(id, new AssessmentPlanRequest
        {
            Components = weights.Select(w => new PlanItemDto(w.Key, w.Value, counts?.GetValueOrDefault(w.Key, 1) ?? 1)).ToList()
        }, ct);
        TempData.Flash(FlashKind.Success, $"Değerlendirme planı: {Ui.Plan(course.Plan)}.");
        return Redirect(Url.Action(nameof(Details), new { id }) + "#plan");
    }

    /// <summary>5.3 Toplu rapor kimliksiz iner; kimlikli indirme açıkça istenir ve kayda geçer.</summary>
    private async Task<TermReportDto> TermForDownloadAsync(Guid id, bool identified, string what, CancellationToken ct)
    {
        var report = await services.GetRequiredService<TermReportService>().BuildAsync(id, ct);
        if (!identified)
            return TermReportService.Anonymize(report);
        await services.GetRequiredService<Sds.Application.Audit.ExportAudit>().IdentifiedAsync("Course", id, what, ct);
        return report;
    }

    /// <summary>7.1 Dönem raporu (Word).</summary>
    public async Task<IActionResult> TermWord(Guid id, bool kimlikli, CancellationToken ct)
    {
        var report = await TermForDownloadAsync(id, kimlikli, "dönem raporu (Word)", ct);
        var bytes = services.GetRequiredService<IWordReportRenderer>().TermReport(report, await TermHeader(id, ct));
        return File(bytes, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", ExcelForms.FileName($"{report.Course.Code}_Donem_Raporu.docx"));
    }

    public async Task<IActionResult> TermExcel(Guid id, bool kimlikli, CancellationToken ct)
    {
        var report = await TermForDownloadAsync(id, kimlikli, "dönem analizi (Excel)", ct);
        var forms = services.GetRequiredService<ExcelForms>();
        var bytes = services.GetRequiredService<IExcelExporter>().TermAnalysis(forms.Header() with { Report = await TermHeader(id, ct) }, report);
        return File(bytes, ExcelForms.ContentType, ExcelForms.FileName($"{report.Course.Code}_Donem_Analizi.xlsx"));
    }

    /// <summary>6.2 Dönem raporu (PDF).</summary>
    public async Task<IActionResult> TermPdf(Guid id, bool kimlikli, CancellationToken ct)
    {
        var report = await TermForDownloadAsync(id, kimlikli, "dönem raporu (PDF)", ct);
        return DocumentFile(ReportDocuments.Term(await TermHeader(id, ct), report), "pdf");
    }

    /// <summary>6.2 Ders öğrenme çıktısı raporu (PDF, Excel, Word).</summary>
    public async Task<IActionResult> OutcomesFile(Guid id, string format, CancellationToken ct)
    {
        var report = await services.GetRequiredService<TermReportService>().BuildAsync(id, ct);
        return DocumentFile(ReportDocuments.CourseOutcomes(await TermHeader(id, ct), report), format);
    }

    private Task<ReportHeaderDto> TermHeader(Guid courseId, CancellationToken ct) =>
        services.GetRequiredService<ReportHeaderService>().CourseAsync(courseId, null, ct);

    private FileContentResult DocumentFile(ReportDocument doc, string format)
    {
        var (bytes, type, name) = ReportFile.Render(services.GetRequiredService<IReportDocumentRenderer>(), doc, format);
        return File(bytes, type, name);
    }

    [Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> Create(CancellationToken ct) =>
        View("Form", await FormAsync(null, null, ct));

    [HttpPost, Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> Create(CourseRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(null, request, ct));
        var created = await courses.CreateAsync(request, ct);
        TempData.Flash(FlashKind.Success, $"{created.Code} dersi oluşturuldu.");
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    [Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct) =>
        View("Form", await FormAsync(await courses.GetAsync(id, ct), null, ct));

    [HttpPost, Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> Edit(Guid id, CourseRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(await courses.GetAsync(id, ct), request, ct));
        await courses.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Ders güncellendi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await courses.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Ders silindi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> AddInstructor(Guid id, Guid userId, CourseRole role, CancellationToken ct)
    {
        await courses.AddInstructorAsync(id, userId, ct, role);
        TempData.Flash(FlashKind.Success, role == CourseRole.Assistant ? "Yardımcı öğretim elemanı atandı." : "Sorumlu öğretim elemanı atandı.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = Policies.DepartmentHead)]
    public async Task<IActionResult> RemoveInstructor(Guid id, Guid userId, CancellationToken ct)
    {
        await courses.RemoveInstructorAsync(id, userId, ct);
        TempData.Flash(FlashKind.Success, "Atama kaldırıldı.");
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Sorumlu öğretim elemanı yardımcı atar (yetki serviste).</summary>
    [HttpPost]
    public async Task<IActionResult> AddAssistant(Guid id, Guid userId, CancellationToken ct)
    {
        await courses.AddAssistantAsync(id, userId, ct);
        TempData.Flash(FlashKind.Success, "Yardımcı öğretim elemanı atandı.");
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Yardımcının yetkisini kaldırır: sorumlu öğretim elemanı ya da Bölüm Başkanlığı.</summary>
    [HttpPost]
    public async Task<IActionResult> RemoveAssistant(Guid id, Guid userId, CancellationToken ct)
    {
        await courses.RemoveAssistantAsync(id, userId, ct);
        TempData.Flash(FlashKind.Success, "Yardımcının yetkisi kaldırıldı.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<CourseFormViewModel> FormAsync(CourseDto? course, CourseRequest? posted, CancellationToken ct)
    {
        var terms = (await services.GetRequiredService<AcademicTermService>().ListAsync(ct))
            .Where(t => t.Status == nameof(TermStatus.Open) || t.Id == course?.AcademicTermId)
            .ToList();
        return new CourseFormViewModel(course, await courses.DefinableDepartmentsAsync(ct), terms, posted);
    }
}
