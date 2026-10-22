using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sds.Api.Security;
using Sds.Application.Auth;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth) : ControllerBase
{
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var outcome = await auth.LoginAsync(request, ClientIp, ct);
        return outcome.Status switch
        {
            LoginStatus.Success => Ok(outcome.Response),
            LoginStatus.LockedOut => StatusCode(StatusCodes.Status429TooManyRequests,
                new { message = "Çok fazla hatalı deneme. Lütfen daha sonra tekrar deneyin." }),
            _ => Unauthorized(new { message = "E-posta veya şifre hatalı." })
        };
    }

    [HttpPost("change-password")]
    [Authorize(Policy = Policies.Authenticated)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirst("sub")?.Value, out var userId))
            return Unauthorized();

        var outcome = await auth.ChangePasswordAsync(userId, request, ClientIp, ct);
        return outcome.Status switch
        {
            ChangePasswordStatus.Success => NoContent(),
            ChangePasswordStatus.UserNotFound => Unauthorized(),
            _ => BadRequest(new { message = outcome.Message })
        };
    }

    [HttpGet("me")]
    [Authorize(Policy = Policies.Authenticated)]
    public IActionResult Me() => Ok(new
    {
        id = User.FindFirst("sub")?.Value,
        email = User.FindFirst("email")?.Value,
        name = User.FindFirst("name")?.Value,
        roles = User.FindAll("role").Select(c => c.Value),
        mustChangePassword = User.FindFirst("pwd_change")?.Value == "true"
    });
}
