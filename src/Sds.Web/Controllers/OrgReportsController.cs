using Microsoft.AspNetCore.Mvc;
using Sds.Application.Recovery;
using Sds.Application.Reports;
using Sds.Web.Infrastructure;

namespace Sds.Web.Controllers;

/// <summary>7.2 Bölüm/fakülte raporları ve tamamlanma takibi; 7.5 geri dönüşüm ve işlem geri alma.</summary>
public class OrgReportsController(OrganizationReportService org, RecoveryService recovery) : Controller
{
    public async Task<IActionResult> Department(Guid? departmentId, Guid? termId, CancellationToken ct) =>
        View("Organization", await org.DepartmentAsync(departmentId, termId, ct));

    public async Task<IActionResult> Faculty(Guid? termId, CancellationToken ct) =>
        View("Organization", await org.FacultyAsync(termId, ct));

    public async Task<IActionResult> Recycle(CancellationToken ct) => View(await recovery.DeletedAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Restore(Guid id, string kind, CancellationToken ct)
    {
        if (kind == "Course")
            await recovery.RestoreCourseAsync(id, ct);
        else
            await recovery.RestoreExamAsync(id, ct);
        TempData.Flash(FlashKind.Success, kind == "Course" ? "Ders geri yüklendi." : "Sınav geri yüklendi.");
        return RedirectToAction(nameof(Recycle));
    }

    [HttpPost]
    public async Task<IActionResult> UndoScore(Guid examId, Guid changeId, CancellationToken ct)
    {
        await recovery.UndoScoreChangeAsync(examId, changeId, ct);
        TempData.Flash(FlashKind.Success, "Puan değişikliği geri alındı.");
        return RedirectToAction("History", "Exams", new { id = examId });
    }
}
