using Microsoft.AspNetCore.Mvc;
using Sds.Application.Approvals;
using Sds.Application.Courses;
using Sds.Application.OpticalTemplates;
using Sds.Application.Terms;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;

namespace Sds.Web.Controllers;

/// <summary>
/// Onay sayfası: yetkiliye düşen talepler (ders açma → Bölüm Başkanlığı, optik form → Dekanlık) ve kullanıcının
/// kendi talepleri. Talep formları mevcut ders/şablon formlarını kullanır.
/// </summary>
public class ApprovalsController(ApprovalService approvals, IServiceProvider services) : Controller
{
    public async Task<IActionResult> Index(string? tab, CancellationToken ct)
    {
        var canDecide = User.IsDean() || User.IsDepartmentHead();
        var inbox = canDecide ? await approvals.InboxAsync(false, ct) : [];
        var mine = await approvals.MineAsync(ct);
        tab = tab is "mine" or "inbox" ? tab : canDecide && (inbox.Any(r => r.CanDecide) || mine.Count == 0) ? "inbox" : "mine";
        return View(new ApprovalsPageViewModel(inbox, mine, canDecide, tab));
    }

    [HttpPost]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var r = await approvals.ApproveAsync(id, ct);
        TempData.Flash(FlashKind.Success, $"Talep onaylandı: {r.Title}.");
        return RedirectToAction(nameof(Index), new { tab = "inbox" });
    }

    [HttpPost]
    public async Task<IActionResult> Reject(Guid id, string? reason, CancellationToken ct)
    {
        var r = await approvals.RejectAsync(id, reason, ct);
        TempData.Flash(FlashKind.Success, $"Talep reddedildi: {r.Title}.");
        return RedirectToAction(nameof(Index), new { tab = "inbox" });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var r = await approvals.CancelAsync(id, ct);
        TempData.Flash(FlashKind.Success, $"Talep geri çekildi: {r.Title}.");
        return RedirectToAction(nameof(Index), new { tab = "mine" });
    }

    // ---------- Ders açma talebi ----------

    public async Task<IActionResult> RequestCourse(CancellationToken ct) => View("../Courses/Form", await CourseFormAsync(null, ct));

    [HttpPost]
    public async Task<IActionResult> RequestCourse(CourseRequest request, string? requestNote, CancellationToken ct)
    {
        ModelState.Remove(nameof(CourseRequest.DepartmentId));
        if (!ModelState.IsValid)
            return View("../Courses/Form", await CourseFormAsync(request, ct));
        var r = await approvals.RequestCourseAsync(request, requestNote, ct);
        TempData.Flash(FlashKind.Success, $"Ders açma talebi Bölüm Başkanlığının onayına gönderildi: {r.Title}.");
        return RedirectToAction(nameof(Index), new { tab = "mine" });
    }

    // ---------- Optik form talebi ----------

    public async Task<IActionResult> RequestOptical(Guid? templateId, CancellationToken ct)
    {
        var template = templateId is { } id ? await services.GetRequiredService<OpticalTemplateService>().GetAsync(id, ct) : null;
        SetOpticalRequestView(templateId);
        return View("../OpticalTemplates/Form", new OpticalTemplateFormViewModel(template));
    }

    [HttpPost]
    public async Task<IActionResult> RequestOptical(Guid? templateId, OpticalTemplateRequest request, string? requestNote, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var template = templateId is { } id ? await services.GetRequiredService<OpticalTemplateService>().GetAsync(id, ct) : null;
            SetOpticalRequestView(templateId);
            return View("../OpticalTemplates/Form", new OpticalTemplateFormViewModel(template, request));
        }
        var r = await approvals.RequestOpticalTemplateAsync(templateId, request, requestNote, ct);
        TempData.Flash(FlashKind.Success, $"Optik form talebi Dekanlığın onayına gönderildi: {r.Title}.");
        return RedirectToAction(nameof(Index), new { tab = "mine" });
    }

    private void SetOpticalRequestView(Guid? templateId)
    {
        ViewData["RequestMode"] = true;
        ViewData["FormController"] = "Approvals";
        ViewData["FormAction"] = "RequestOptical";
        ViewData["FormRouteTemplateId"] = templateId;
    }

    private async Task<CourseFormViewModel> CourseFormAsync(CourseRequest? posted, CancellationToken ct)
    {
        ViewData["RequestMode"] = true;
        ViewData["FormController"] = "Approvals";
        ViewData["FormAction"] = "RequestCourse";
        var terms = (await services.GetRequiredService<AcademicTermService>().ListAsync(ct))
            .Where(t => t.Status == nameof(TermStatus.Open)).ToList();
        return new CourseFormViewModel(null, [], terms, posted);
    }
}
