using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sds.Application.Auth;
using Sds.Application.Users;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

public class HesapController(OturumServisi oturum, SifreSifirlamaIstekServisi sifirlarma, SifreSifirlamaKodServisi kodlar) : Controller
{
    [HttpGet, AllowAnonymous]
    public IActionResult Giris(string? donusUrl) =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Liste", "Anasayfa") : View(new GirisGorunumModeli { DonusUrl = donusUrl });

    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> Giris(GirisGorunumModeli model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        var cikti = await oturum.GirisAsync(new GirisIstegi { Eposta = model.Eposta, Sifre = model.Sifre }, ct);
        if (cikti.Durum != GirisDurumu.Basari || cikti.Yanit is not { } yanit)
        {
            ModelState.AddModelError("", cikti.Durum == GirisDurumu.HesapKilitli
                ? "Çok fazla hatalı deneme. Lütfen 15 dakika sonra tekrar deneyin."
                : "E-posta veya şifre hatalı.");
            return View(model);
        }

        var u = yanit.Kullanici;
        await OturumAcAsync(u.Id, u.Eposta, u.TamAd, u.Roller, yanit.SifreDegistirmesiGerekir);
        Paneller.Sifirla(Response); // panel her girişte yeniden seçilir

        if (yanit.SifreDegistirmesiGerekir)
            return RedirectToAction(nameof(SifreDegistir));
        // Birden çok rolü olan kullanıcı girişte çalışacağı paneli seçer.
        if (u.Roller.Count(r => r is nameof(KullaniciRolleri.Dekan) or nameof(KullaniciRolleri.BolumBaskani) or nameof(KullaniciRolleri.OgretimElemani)) > 1)
            return RedirectToAction("PanelSec", "Anasayfa", new { donusUrl = Url.IsLocalUrl(model.DonusUrl) ? model.DonusUrl : null });
        return Url.IsLocalUrl(model.DonusUrl) ? Redirect(model.DonusUrl) : RedirectToAction("Liste", "Anasayfa");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult UnutulanSifre() => View(new UnutulanSifreGorunumModeli());

    /// <summary>Yöneticiye şifre sıfırlama talebi iletir; hesabın var olup olmadığı belli edilmez.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> UnutulanSifre(UnutulanSifreGorunumModeli model, string? kip, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);
        if (kip == "code")
        {
            // E-postaya kod gönderilir; hesabın var olup olmadığı yine belli edilmez.
            await kodlar.GonderAsync(model.Eposta, ct);
            TempData.Bildirim(BildirimCesiti.Bilgi, "E-posta adresiniz kayıtlıysa 6 haneli kod gönderildi (15 dakika geçerli).");
            return RedirectToAction(nameof(KodlaSifirla), new { eposta = model.Eposta });
        }
        await sifirlarma.TeslimEtAsync(new SifreSifirlamaTeslimIstegi { Eposta = model.Eposta }, ct);
        return View("UnutulanSifreGonderildi", model);
    }

    [HttpGet, AllowAnonymous]
    public IActionResult KodlaSifirla(string? eposta) => View(new KodlaSifirlamaGorunumModeli { Eposta = eposta ?? "" });

    /// <summary>E-postadaki kodla yeni şifre belirlenir.</summary>
    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> KodlaSifirla(KodlaSifirlamaGorunumModeli model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);
        var cikti = await kodlar.SifirlaAsync(model.Eposta, model.Kod, model.YeniSifre, model.OnaylamaSifresi, ct);
        if (cikti.Durum != KodSifirlamaDurumu.Basari)
        {
            ModelState.AddModelError(cikti.Durum == KodSifirlamaDurumu.GecersizKod ? nameof(model.Kod) : nameof(model.YeniSifre), cikti.Hata!);
            return View(model);
        }
        TempData.Bildirim(BildirimCesiti.Basari, "Şifreniz değiştirildi. Yeni şifrenizle giriş yapabilirsiniz.");
        return RedirectToAction(nameof(Giris));
    }

    [HttpGet, Authorize(Policy = Politikalar.KimligiDogrulanmis)]
    public IActionResult SifreDegistir() => View(new SifreDegistirmeGorunumModeli());

    [HttpPost, Authorize(Policy = Politikalar.KimligiDogrulanmis)]
    public async Task<IActionResult> SifreDegistir(SifreDegistirmeGorunumModeli model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        var cikti = await oturum.SifreDegistirAsync(
            new SifreDegistirmeIstegi { GuncelSifre = model.GuncelSifre, YeniSifre = model.YeniSifre }, ct);
        if (cikti.Durum != SifreDegistirmeDurumu.Basari)
        {
            ModelState.AddModelError(cikti.Durum == SifreDegistirmeDurumu.YanlisGuncelSifre ? nameof(model.GuncelSifre) : "",
                cikti.Mesaj ?? "Şifre değiştirilemedi.");
            return View(model);
        }

        // Oturum yenilenir: şifre değiştirme zorunluluğu kalkar.
        var me = await oturum.GuncelKullaniciGetirAsync(HttpContext.RequestAborted);
        await OturumAcAsync(me.Id, me.Eposta ?? "", me.Ad ?? "", me.Roller, sifreDegistirmesiGerekir: false);
        TempData.Bildirim(BildirimCesiti.Basari, "Şifreniz değiştirildi.");
        return RedirectToAction("Liste", "Anasayfa");
    }

    [HttpPost, Authorize(Policy = Politikalar.KimligiDogrulanmis)]
    public async Task<IActionResult> Cikis()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Giris));
    }

    [HttpGet, Authorize(Policy = Politikalar.KimligiDogrulanmis)]
    public IActionResult ErisimEngellendi()
    {
        if (User.FindFirst(Talepler.SifreDegisikligi)?.Value == "true")
            return RedirectToAction(nameof(SifreDegistir));
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View("Hata", new HataGorunumModeli(403, "Bu sayfayı görüntüleme yetkiniz yok."));
    }

    private Task OturumAcAsync(Guid id, string eposta, string ad, IEnumerable<string> roller, bool sifreDegistirmesiGerekir)
    {
        var talepler = new List<Claim>
        {
            new(Talepler.Konu, id.ToString()),
            new(Talepler.Eposta, eposta),
            new(Talepler.Ad, ad),
            new(Talepler.SifreDegisikligi, sifreDegistirmesiGerekir ? "true" : "false")
        };
        talepler.AddRange(roller.Select(r => new Claim(Talepler.Rol, r)));
        var kimlik = new ClaimsIdentity(talepler, CookieAuthenticationDefaults.AuthenticationScheme, Talepler.Ad, Talepler.Rol);
        return HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(kimlik));
    }
}
