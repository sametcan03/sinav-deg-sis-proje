using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/system")]
public class SistemController : ControllerBase
{
    // Attribute yok: varsayılan (fallback) politika -> giriş yapmış + şifresi güncel kullanıcı
    [HttpGet("ping")]
    public IActionResult Ping() => Ok(new { durum = "ok", zaman = DateTime.UtcNow });

    [HttpGet("dean-ping")]
    [Authorize(Policy = Politikalar.Dekan)]
    public IActionResult DekanPing() => Ok(new { durum = "dean ok" });

    /// <summary>
    /// Hata kaydı denemesi (Dekanlık): bilerek beklenmeyen hata üretir; kaydın Denetim sayfasına "Hata" olarak düştüğü
    /// kurulumdan sonra böyle doğrulanır.
    /// </summary>
    [HttpPost("error-check")]
    [Authorize(Policy = Politikalar.Dekan)]
    public IActionResult HataKontrolEt() =>
        throw new InvalidOperationException("Hata kaydı denemesi (öğrenci 203302001, ogrenci@ornek.edu.tr)");
}
