using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sds.Api.Security;
using Sds.Application.Auth;
using Sds.Application.Users;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class OturumController(OturumServisi oturum, SifreSifirlamaIstekServisi sifirlarma, SifreSifirlamaKodServisi kodlar) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Giris(GirisIstegi istek, CancellationToken ct)
    {
        var cikti = await oturum.GirisAsync(istek, ct);
        return cikti.Durum switch
        {
            GirisDurumu.Basari => Ok(cikti.Yanit),
            GirisDurumu.HesapKilitli => StatusCode(StatusCodes.Status429TooManyRequests,
                new { mesaj = "Çok fazla hatalı deneme. Lütfen daha sonra tekrar deneyin." }),
            _ => Unauthorized(new { mesaj = "E-posta veya şifre hatalı." })
        };
    }

    /// <summary>
    /// "Şifremi unuttum": yöneticiye şifre sıfırlama talebi iletir. Hesabın var olup olmadığı sızdırılmaz;
    /// yanıt her durumda 202'dir.
    /// </summary>
    [HttpPost("password-reset-requests")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> IstekSifreSifirla(SifreSifirlamaTeslimIstegi istek, CancellationToken ct)
    {
        await sifirlarma.TeslimEtAsync(istek, ct);
        return Accepted(new { mesaj = "Bu e-posta kayıtlıysa talebiniz yöneticiye iletildi." });
    }

    public record KodSifirlamaIstegi(string Eposta);
    public record KodlaSifirlamaGovdesi(string Eposta, string Kod, string YeniSifre, string OnaylamaSifresi);

    /// <summary>E-postaya 6 haneli şifre sıfırlama kodu gönderir (15 dk geçerli). Yanıt her durumda 202'dir.</summary>
    [HttpPost("password-reset-code")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> SifirlaKodGonder(KodSifirlamaIstegi istek, CancellationToken ct)
    {
        await kodlar.GonderAsync(istek.Eposta ?? "", ct);
        return Accepted(new { mesaj = "Bu e-posta kayıtlıysa sıfırlama kodu gönderildi." });
    }

    /// <summary>Koda göre yeni şifre belirler.</summary>
    [HttpPost("reset-with-code")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> KodlaSifirla(KodlaSifirlamaGovdesi govde, CancellationToken ct)
    {
        var cikti = await kodlar.SifirlaAsync(govde.Eposta ?? "", govde.Kod ?? "", govde.YeniSifre ?? "", govde.OnaylamaSifresi ?? "", ct);
        return cikti.Durum == KodSifirlamaDurumu.Basari
            ? NoContent()
            : Problem(statusCode: 400, title: cikti.Hata);
    }

    [HttpPost("change-password")]
    [Authorize(Policy = Politikalar.KimligiDogrulanmis)]
    public async Task<IActionResult> SifreDegistir(SifreDegistirmeIstegi istek, CancellationToken ct)
    {
        var cikti = await oturum.SifreDegistirAsync(istek, ct);
        return cikti.Durum switch
        {
            SifreDegistirmeDurumu.Basari => NoContent(),
            SifreDegistirmeDurumu.KullaniciBulunamadi => Unauthorized(),
            _ => BadRequest(new { mesaj = cikti.Mesaj })
        };
    }

    [HttpGet("me")]
    [Authorize(Policy = Politikalar.KimligiDogrulanmis)]
    public async Task<ActionResult<BenYaniti>> Ben(CancellationToken ct) => await oturum.GuncelKullaniciGetirAsync(ct);
}
