using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;
using Sds.Application.Organization;
using Sds.Web.Infrastructure;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

[Authorize(Policy = Policies.AdminOnly)]
public class FacultiesController(FacultyService faculties) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await faculties.ListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create(FacultyRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(nameof(Index), await faculties.ListAsync(ct));
        var created = await faculties.CreateAsync(request, ct);
        TempData.Flash(FlashKind.Success, $"\"{created.Name}\" eklendi.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(Guid id, CancellationToken ct) =>
        View((await faculties.ListAsync(ct)).FirstOrDefault(f => f.Id == id) ?? throw new NotFoundException("Fakülte bulunamadı."));

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, FacultyRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(new FacultyDto(id, request.Name));
        await faculties.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Fakülte güncellendi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await faculties.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Fakülte silindi.");
        return RedirectToAction(nameof(Index));
    }
}
