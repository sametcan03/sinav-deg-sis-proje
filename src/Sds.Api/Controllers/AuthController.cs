using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sds.Api.Security;
using Sds.Application.Auth;
using Sds.Application.Users;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, PasswordResetRequestService resets, PasswordResetCodeService codes) : ControllerBase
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

    public record ResetCodeRequest(string Email);
    public record ResetWithCodeBody(string Email, string Code, string NewPassword, string ConfirmPassword);

    /// <summary>E-postaya 6 haneli şifre sıfırlama kodu gönderir (15 dk geçerli). Yanıt her durumda 202'dir.</summary>
    [HttpPost("password-reset-code")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> SendResetCode(ResetCodeRequest request, CancellationToken ct)
    {
        await codes.SendAsync(request.Email ?? "", ct);
        return Accepted(new { message = "Bu e-posta kayıtlıysa sıfırlama kodu gönderildi." });
    }

    /// <summary>Koda göre yeni şifre belirler.</summary>
    [HttpPost("reset-with-code")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> ResetWithCode(ResetWithCodeBody body, CancellationToken ct)
    {
        var outcome = await codes.ResetAsync(body.Email ?? "", body.Code ?? "", body.NewPassword ?? "", body.ConfirmPassword ?? "", ct);
        return outcome.Status == CodeResetStatus.Success
            ? NoContent()
            : Problem(statusCode: 400, title: outcome.Error);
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
