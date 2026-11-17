using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Users;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Şifre sıfırlama talepleri (Dekanlık Yönetimi ve Bölüm Başkanlığı, kendi kapsamlarında).</summary>
[Authorize(Policy = Policies.AccountManager)]
public class PasswordResetsController(PasswordResetRequestService resets) : Controller
{
    public async Task<IActionResult> Index(ResetRequestStatus? status, CancellationToken ct)
    {
        ViewData["Status"] = status;
        return View(await resets.ListAsync(status, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        var result = await resets.ApproveAsync(id, ct);
        // Geçici şifre yalnızca bu yanıtta gösterilir (yönlendirme yapılmaz).
        return View("~/Views/Users/Password.cshtml", new TemporaryPasswordViewModel(result.User, result.TemporaryPassword, IsNew: false, FromRequest: true));
    }

    [HttpPost]
    public async Task<IActionResult> Reject(Guid id, CancellationToken ct)
    {
        var request = await resets.RejectAsync(id, ct);
        TempData.Flash(FlashKind.Success, $"{request.UserFullName} kullanıcısının talebi reddedildi.");
        return RedirectToAction(nameof(Index));
    }
}
