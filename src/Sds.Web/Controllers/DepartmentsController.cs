using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;
using Sds.Application.Organization;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

[Authorize(Policy = Policies.AdminOnly)]
public class DepartmentsController(DepartmentService departments, FacultyService faculties) : Controller
{
    public async Task<IActionResult> Index(Guid? facultyId, CancellationToken ct) =>
        View(new DepartmentsViewModel(await departments.ListAsync(facultyId, ct), await faculties.ListAsync(ct), facultyId));

    [HttpPost]
    public async Task<IActionResult> Create(DepartmentRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(nameof(Index), new DepartmentsViewModel(
                await departments.ListAsync(request.FacultyId, ct), await faculties.ListAsync(ct), request.FacultyId));
        var created = await departments.CreateAsync(request, ct);
        TempData.Flash(FlashKind.Success, $"\"{created.Name}\" eklendi.");
        return RedirectToAction(nameof(Index), new { facultyId = request.FacultyId });
    }

    public async Task<IActionResult> Edit(Guid id, CancellationToken ct) =>
        View(new DepartmentEditViewModel(
            (await departments.ListAsync(null, ct)).FirstOrDefault(d => d.Id == id) ?? throw new NotFoundException("Bölüm bulunamadı."),
            await faculties.ListAsync(ct)));

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, DepartmentRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(new DepartmentEditViewModel(new DepartmentDto(id, request.FacultyId, "", request.Name), await faculties.ListAsync(ct)));
        await departments.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Bölüm güncellendi.");
        return RedirectToAction(nameof(Index), new { facultyId = request.FacultyId });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await departments.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Bölüm silindi.");
        return RedirectToAction(nameof(Index));
    }
}
