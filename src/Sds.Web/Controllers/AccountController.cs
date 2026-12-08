using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sds.Application.Auth;
using Sds.Application.Users;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

public class AccountController(AuthService auth, PasswordResetRequestService resets, PasswordResetCodeService codes) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl) =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        var outcome = await auth.LoginAsync(new LoginRequest { Email = model.Email, Password = model.Password }, ct);
        if (outcome.Status != LoginStatus.Success || outcome.Response is not { } response)
        {
            ModelState.AddModelError("", outcome.Status == LoginStatus.LockedOut
                ? "Çok fazla hatalı deneme. Lütfen 15 dakika sonra tekrar deneyin."
                : "E-posta veya şifre hatalı.");
            return View(model);
        }

        var u = response.User;
        await SignInAsync(u.Id, u.Email, u.FullName, u.Roles, response.MustChangePassword);

        if (response.MustChangePassword)
            return RedirectToAction(nameof(ChangePassword));
        return Url.IsLocalUrl(model.ReturnUrl) ? Redirect(model.ReturnUrl) : RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    /// <summary>Yöneticiye şifre sıfırlama talebi iletir; hesabın var olup olmadığı belli edilmez.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, string? mode, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);
        if (mode == "code")
        {
            // E-postaya kod gönderilir; hesabın var olup olmadığı yine belli edilmez.
            await codes.SendAsync(model.Email, ct);
            TempData.Flash(FlashKind.Info, "E-posta adresiniz kayıtlıysa 6 haneli kod gönderildi (15 dakika geçerli).");
            return RedirectToAction(nameof(ResetWithCode), new { email = model.Email });
        }
        await resets.SubmitAsync(new PasswordResetSubmitRequest { Email = model.Email }, ct);
        return View("ForgotPasswordSent", model);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResetWithCode(string? email) => View(new ResetWithCodeViewModel { Email = email ?? "" });

    /// <summary>E-postadaki kodla yeni şifre belirlenir.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> ResetWithCode(ResetWithCodeViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);
        var outcome = await codes.ResetAsync(model.Email, model.Code, model.NewPassword, model.ConfirmPassword, ct);
        if (outcome.Status != CodeResetStatus.Success)
        {
            ModelState.AddModelError(outcome.Status == CodeResetStatus.InvalidCode ? nameof(model.Code) : nameof(model.NewPassword), outcome.Error!);
            return View(model);
        }
        TempData.Flash(FlashKind.Success, "Şifreniz değiştirildi. Yeni şifrenizle giriş yapabilirsiniz.");
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, Authorize(Policy = Policies.Authenticated)]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost, Authorize(Policy = Policies.Authenticated)]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        var outcome = await auth.ChangePasswordAsync(
            new ChangePasswordRequest { CurrentPassword = model.CurrentPassword, NewPassword = model.NewPassword }, ct);
        if (outcome.Status != ChangePasswordStatus.Success)
        {
            ModelState.AddModelError(outcome.Status == ChangePasswordStatus.WrongCurrentPassword ? nameof(model.CurrentPassword) : "",
                outcome.Message ?? "Şifre değiştirilemedi.");
            return View(model);
        }

        // Oturum yenilenir: şifre değiştirme zorunluluğu kalkar.
        var me = await auth.GetCurrentUserAsync(HttpContext.RequestAborted);
        await SignInAsync(me.Id, me.Email ?? "", me.Name ?? "", me.Roles, mustChangePassword: false);
        TempData.Flash(FlashKind.Success, "Şifreniz değiştirildi.");
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, Authorize(Policy = Policies.Authenticated)]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, Authorize(Policy = Policies.Authenticated)]
    public IActionResult AccessDenied()
    {
        if (User.FindFirst(Claims.PasswordChange)?.Value == "true")
            return RedirectToAction(nameof(ChangePassword));
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("Error", new ErrorViewModel(403, "Bu sayfayı görüntüleme yetkiniz yok."));
    }

    private Task SignInAsync(Guid id, string email, string name, IEnumerable<string> roles, bool mustChangePassword)
    {
        var claims = new List<Claim>
        {
            new(Claims.Subject, id.ToString()),
            new(Claims.Email, email),
            new(Claims.Name, name),
            new(Claims.PasswordChange, mustChangePassword ? "true" : "false")
        };
        claims.AddRange(roles.Select(r => new Claim(Claims.Role, r)));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, Claims.Name, Claims.Role);
        return HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
