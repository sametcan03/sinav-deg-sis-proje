using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sds.Api.Security;
using Sds.Application.Auth;
using Sds.Application.Users;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class OturumController(OturumServisi oturum, DogrulamaKoduServisi kodlar) : ControllerBase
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

    public record KodIstegi(string Eposta);
    public record KodDogrulamaGovdesi(string Eposta, string Kod);
    public record SifreBelirlemeGovdesi(string Eposta, string Belirtec, string YeniSifre, string OnaylamaSifresi);

    /// <summary>
    /// İlk giriş / şifremi unuttum, 1. adım: kurum e-postasına 6 haneli kod gönderir (10 dk geçerli).
    /// Adres kayıtlı olsa da olmasa da yanıt aynıdır (202); yalnız izinli alan adları kabul edilir (400).
    /// </summary>
    [HttpPost("code")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> KodGonder(KodIstegi istek, CancellationToken ct)
    {
        var cikti = await kodlar.KodGonderAsync(istek.Eposta ?? "", ct);
        return cikti.Durum == KodIstekDurumu.Gonderildi ? Accepted(new { mesaj = cikti.Mesaj }) : Problem(statusCode: 400, title: cikti.Mesaj);
    }

    /// <summary>2. adım: kodu doğrular; doğruysa şifre belirleme belirteci döner (10 dk, tek kullanımlık).</summary>
    [HttpPost("code/verify")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> KodDogrula(KodDogrulamaGovdesi govde, CancellationToken ct)
    {
        var cikti = await kodlar.DogrulaAsync(govde.Eposta ?? "", govde.Kod ?? "", ct);
        return cikti.Basarili ? Ok(new { belirtec = cikti.Belirtec, ilkGiris = cikti.IlkGiris }) : Problem(statusCode: 400, title: cikti.Hata);
    }

    /// <summary>3. adım: belirteçle yeni şifreyi kaydeder (bcrypt).</summary>
    [HttpPost("code/set-password")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> SifreBelirle(SifreBelirlemeGovdesi govde, CancellationToken ct)
    {
        var cikti = await kodlar.SifreBelirleAsync(govde.Eposta ?? "", govde.Belirtec ?? "", govde.YeniSifre ?? "", govde.OnaylamaSifresi ?? "", ct);
        return cikti.Durum == SifreBelirlemeDurumu.Basari ? NoContent() : Problem(statusCode: 400, title: cikti.Hata);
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
