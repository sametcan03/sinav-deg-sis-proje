using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sds.Api.Security;
using Sds.Application.Auth;
using Sds.Application.Users;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, PasswordResetRequestService resets) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var outcome = await auth.LoginAsync(request, ct);
        return outcome.Status switch
        {
            LoginStatus.Success => Ok(outcome.Response),
            LoginStatus.LockedOut => StatusCode(StatusCodes.Status429TooManyRequests,
                new { message = "Çok fazla hatalı deneme. Lütfen daha sonra tekrar deneyin." }),
            _ => Unauthorized(new { message = "E-posta veya şifre hatalı." })
        };
    }

    /// <summary>
    /// "Şifremi unuttum": yöneticiye şifre sıfırlama talebi iletir. Hesabın var olup olmadığı sızdırılmaz;
    /// yanıt her durumda 202'dir.
    /// </summary>
    [HttpPost("password-reset-requests")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> RequestPasswordReset(PasswordResetSubmitRequest request, CancellationToken ct)
    {
        await resets.SubmitAsync(request, ct);
        return Accepted(new { message = "Bu e-posta kayıtlıysa talebiniz yöneticiye iletildi." });
    }

    [HttpPost("change-password")]
    [Authorize(Policy = Policies.Authenticated)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var outcome = await auth.ChangePasswordAsync(request, ct);
        return outcome.Status switch
        {
            ChangePasswordStatus.Success => NoContent(),
            ChangePasswordStatus.UserNotFound => Unauthorized(),
            _ => BadRequest(new { message = outcome.Message })
        };
    }

    [HttpGet("me")]
    [Authorize(Policy = Policies.Authenticated)]
    public async Task<ActionResult<MeResponse>> Me(CancellationToken ct) => await auth.GetCurrentUserAsync(ct);
}
