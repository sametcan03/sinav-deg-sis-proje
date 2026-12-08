using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;
using Sds.Application.Organization;
using Sds.Web.Infrastructure;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Fakülteler kurulumda oluşur; Dekanlık Yönetimi kendi fakültesinin adını düzenler.</summary>
[Authorize(Policy = Policies.Dean)]
public class FacultiesController(FacultyService faculties) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await faculties.ListAsync(ct));

    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var faculty = (await faculties.ListAsync(ct)).FirstOrDefault(f => f.Id == id) ?? throw new NotFoundException("Fakülte bulunamadı.");
        if (!faculty.IsMine)
            throw new ForbiddenException("Fakülte adını yalnızca fakültenin Dekanlık Yönetimi değiştirir; bu fakülte sizin fakülteniz değil.");
        return View(faculty);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, FacultyRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(new FacultyDto(id, request.Name, true));
        await faculties.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Fakülte güncellendi.");
        return RedirectToAction(nameof(Index));
    }
}
