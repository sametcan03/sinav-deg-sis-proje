using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/system")]
public class SystemController : ControllerBase
{
    // Attribute yok: varsayılan (fallback) politika -> giriş yapmış + şifresi güncel kullanıcı
    [HttpGet("ping")]
    public IActionResult Ping() => Ok(new { status = "ok", time = DateTime.UtcNow });

    [HttpGet("admin-ping")]
    [Authorize(Policy = Policies.AdminOnly)]
    public IActionResult AdminPing() => Ok(new { status = "admin ok" });
}
