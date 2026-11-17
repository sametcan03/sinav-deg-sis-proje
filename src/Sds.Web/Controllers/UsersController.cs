using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Organization;
using Sds.Application.Users;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

[Authorize(Policy = Policies.AccountManager)]
public class UsersController(UserService users) : Controller
{
    public async Task<IActionResult> Index(string? search, CancellationToken ct)
    {
        ViewData["Search"] = search;
        return View(await users.ListAsync(search, ct));
    }

    public async Task<IActionResult> Create(CancellationToken ct) =>
        View("Form", await FormAsync(null, null, null, ct));

    [HttpPost]
    public async Task<IActionResult> Create(CreateUserRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(null, request, null, ct));
        var result = await users.CreateAsync(request, ct);
        // Geçici şifre yalnızca bu yanıtta görünür; yönlendirme yapılmaz ki adres çubuğunda/geçmişte kalmasın.
        return View("Password", new TemporaryPasswordViewModel(result.User, result.TemporaryPassword, IsNew: true));
    }

    public async Task<IActionResult> Edit(Guid id, CancellationToken ct) =>
        View("Form", await FormAsync(await users.GetAsync(id, ct), null, null, ct));

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, UpdateUserRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(await users.GetAsync(id, ct), null, request, ct));
        await users.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Kullanıcı güncellendi.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(Guid id, CancellationToken ct)
    {
        var result = await users.ResetPasswordAsync(id, ct);
        return View("Password", new TemporaryPasswordViewModel(await users.GetAsync(id, ct), result.TemporaryPassword, IsNew: false));
    }

    private async Task<UserFormViewModel> FormAsync(
        UserDto? user, CreateUserRequest? create, UpdateUserRequest? update, CancellationToken ct) =>
        new(user, await users.AssignableDepartmentsAsync(ct), users.AssignableRoles(), create, update);
}
