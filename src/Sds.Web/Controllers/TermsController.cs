using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;
using Sds.Application.Terms;
using Sds.Web.Infrastructure;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Akademik dönemler: Dekanlık açar, kapatır, yeniden açar, arşivler.</summary>
[Authorize(Policy = Policies.CanManageTerms)]
public class TermsController(AcademicTermService terms) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await terms.ListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create(AcademicTermRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(nameof(Index), await terms.ListAsync(ct));
        var created = await terms.CreateAsync(request, ct);
        TempData.Flash(FlashKind.Success, $"{Title(created)} dönemi açıldı.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        var term = await terms.CloseAsync(id, ct);
        TempData.Flash(FlashKind.Success, $"{Title(term)} dönemi kapatıldı; derslerin verileri artık değiştirilemez.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Reopen(Guid id, CancellationToken ct)
    {
        var term = await terms.ReopenAsync(id, ct);
        TempData.Flash(FlashKind.Success, $"{Title(term)} dönemi yeniden açıldı.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Archive(Guid id, CancellationToken ct)
    {
        var term = await terms.ArchiveAsync(id, ct);
        TempData.Flash(FlashKind.Success, $"{Title(term)} dönemi arşivlendi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await terms.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Dönem silindi.");
        return RedirectToAction(nameof(Index));
    }

    private static string Title(AcademicTermDto t) => $"{t.Year} {Ui.Term(t.Season)}";
}
