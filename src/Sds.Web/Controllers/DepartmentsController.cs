using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;
using Sds.Application.Organization;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

[Authorize(Policy = Policies.Dean)]
/// <summary>Bölümler: Dekanlık Yönetimi kendi fakültesinin bölümlerini tanımlar ve düzenler.</summary>
public class DepartmentsController(DepartmentService departments, FacultyService faculties, OrgScope org) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var (mine, list) = await MyFacultyAsync(ct);
        return View(new DepartmentsViewModel(await departments.ListAsync(mine, ct), list, mine));
    }

    [HttpPost]
    public async Task<IActionResult> Create(DepartmentRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var (mine, list) = await MyFacultyAsync(ct);
            return View(nameof(Index), new DepartmentsViewModel(await departments.ListAsync(mine, ct), list, mine));
        }
        var created = await departments.CreateAsync(request, ct);
        TempData.Flash(FlashKind.Success, $"\"{created.Name}\" eklendi.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(Guid id, CancellationToken ct) =>
        View(new DepartmentEditViewModel(
            (await departments.ListAsync(null, ct)).FirstOrDefault(d => d.Id == id) ?? throw new NotFoundException("Bölüm bulunamadı."),
            (await MyFacultyAsync(ct)).Faculties));

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, DepartmentRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(new DepartmentEditViewModel(new DepartmentDto(id, request.FacultyId, "", request.Name), (await MyFacultyAsync(ct)).Faculties));
        await departments.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Bölüm güncellendi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await departments.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Bölüm silindi.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Dekanlığın fakültesi (seçimlerde yalnızca o görünür).</summary>
    private async Task<(Guid? FacultyId, List<FacultyDto> Faculties)> MyFacultyAsync(CancellationToken ct)
    {
        var mine = (await org.MeAsync(ct)).FacultyId;
        return (mine, (await faculties.ListAsync(ct)).Where(f => f.Id == mine).ToList());
    }
}
