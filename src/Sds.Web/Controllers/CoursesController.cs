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

/// <summary>Dersler: herkes kendi kapsamındaki dersleri görür; ders tanımlama ve hoca atama Admin'dedir.</summary>
public class CoursesController(
    CourseService courses, CourseScope scope, OutcomeService outcomes, ExamService exams,
    DepartmentService departments, IServiceProvider services) : Controller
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
        List<UserDto> instructors = [];
        if (User.IsAdmin())
            instructors = (await services.GetRequiredService<UserService>().ListAsync(null, ct))
                .Where(u => u.IsActive && u.Roles.Contains(nameof(UserRoles.Instructor))
                            && course.Instructors.All(i => i.UserId != u.Id))
                .ToList();
        var completed = await exams.CompletedTypesAsync(id, ct);
        var blockers = Enum.GetValues<ExamType>()
            .Select(t => (t, ExamService.OrderBlocker(t, completed)))
            .Where(x => x.Item2 is not null)
            .ToDictionary(x => x.t.ToString(), x => x.Item2!);
        return View(new CourseDetailsViewModel(course, canManage,
            await outcomes.ListAsync(id, ct), await exams.ListAsync(id, ct), instructors, blockers));
    }

    // ---------- Dönem değerlendirmesi ----------

    public async Task<IActionResult> Term(Guid id, CancellationToken ct) =>
        View(new TermPageViewModel(
            await services.GetRequiredService<TermReportService>().BuildAsync(id, ct),
            await scope.CanManageAsync(id, ct)));

    [HttpPost]
    public async Task<IActionResult> Weights(Guid id, int midtermWeight, CancellationToken ct)
    {
        if (midtermWeight is < 0 or > 100)
            throw new BadRequestException("Vize ağırlığı 0 ile 100 arasında olmalı.", "midtermWeight");
        await courses.SetMidtermWeightAsync(id, new CourseWeightRequest { MidtermWeight = midtermWeight }, ct);
        TempData.Flash(FlashKind.Success, $"Sınav ağırlığı: vize %{midtermWeight}, final %{100 - midtermWeight}.");
        return RedirectToAction(nameof(Term), new { id });
    }

    public async Task<IActionResult> TermExcel(Guid id, CancellationToken ct)
    {
        var report = await services.GetRequiredService<TermReportService>().BuildAsync(id, ct);
        var forms = services.GetRequiredService<ExcelForms>();
        var bytes = services.GetRequiredService<IExcelExporter>().TermAnalysis(forms.Header(), report);
        return File(bytes, ExcelForms.ContentType, ExcelForms.FileName($"{report.Course.Code}_Donem_Analizi.xlsx"));
    }

    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Create(CancellationToken ct) =>
        View("Form", await FormAsync(null, null, ct));

    [HttpPost, Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Create(CourseRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(null, request, ct));
        var created = await courses.CreateAsync(request, ct);
        TempData.Flash(FlashKind.Success, $"{created.Code} dersi oluşturuldu.");
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct) =>
        View("Form", await FormAsync(await courses.GetAsync(id, ct), null, ct));

    [HttpPost, Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Edit(Guid id, CourseRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(await courses.GetAsync(id, ct), request, ct));
        await courses.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Ders güncellendi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await courses.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Ders silindi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> AddInstructor(Guid id, Guid userId, CancellationToken ct)
    {
        await courses.AddInstructorAsync(id, userId, ct);
        TempData.Flash(FlashKind.Success, "Öğretim üyesi derse atandı.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> RemoveInstructor(Guid id, Guid userId, CancellationToken ct)
    {
        await courses.RemoveInstructorAsync(id, userId, ct);
        TempData.Flash(FlashKind.Success, "Atama kaldırıldı.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<CourseFormViewModel> FormAsync(CourseDto? course, CourseRequest? posted, CancellationToken ct)
    {
        var terms = (await services.GetRequiredService<AcademicTermService>().ListAsync(ct))
            .Where(t => t.Status == nameof(TermStatus.Open) || t.Id == course?.AcademicTermId)
            .ToList();
        return new CourseFormViewModel(course, await departments.ListAsync(null, ct), terms, posted);
    }
}
