using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sds.Application.Auth;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

public class HesapController(OturumServisi oturum, DogrulamaKoduServisi kodlar) : Controller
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
        await OturumAcAsync(u.Id, u.Eposta, u.TamAd, u.Roller, yanit.SifreDegistirmesiGerekir, yanit.GuvenlikDamgasi);
        Paneller.Sifirla(Response); // panel her girişte yeniden seçilir

        if (yanit.SifreDegistirmesiGerekir)
            return RedirectToAction(nameof(SifreDegistir));
        // Birden çok rolü olan kullanıcı girişte çalışacağı paneli seçer.
        if (u.Roller.Count(r => r is nameof(KullaniciRolleri.Dekan) or nameof(KullaniciRolleri.BolumBaskani) or nameof(KullaniciRolleri.OgretimElemani)) > 1)
            return RedirectToAction("PanelSec", "Anasayfa", new { donusUrl = Url.IsLocalUrl(model.DonusUrl) ? model.DonusUrl : null });
        return Url.IsLocalUrl(model.DonusUrl) ? Redirect(model.DonusUrl) : RedirectToAction("Liste", "Anasayfa");
    }

    // ---------- İlk giriş / Şifremi unuttum: e-posta → 6 haneli kod → yeni şifre ----------
    // Adres ve şifre belirleme belirteci adres çubuğunda değil, şifreli TempData çerezinde taşınır.
    private const string KodEpostasi = "kod-eposta";
    private const string KodBelirteci = "kod-belirtec";
    private const string KodIlkGiris = "kod-ilk-giris";

    [HttpGet, AllowAnonymous]
    public IActionResult UnutulanSifre() => RedirectToAction(nameof(KodIste));

    [HttpGet, AllowAnonymous]
    public IActionResult KodIste() => View(new KodIsteGorunumModeli { Eposta = TempData.Peek(KodEpostasi) as string ?? "" });

    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> KodIste(KodIsteGorunumModeli model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);
        var cikti = await kodlar.KodGonderAsync(model.Eposta, ct);
        if (cikti.Durum != KodIstekDurumu.Gonderildi)
        {
            ModelState.AddModelError(nameof(model.Eposta), cikti.Mesaj);
            return View(model);
        }
        TempData[KodEpostasi] = model.Eposta.Trim().ToLowerInvariant();
        TempData.Bildirim(BildirimCesiti.Bilgi, cikti.Mesaj);
        return RedirectToAction(nameof(KodDogrula));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult KodDogrula() => View(new KodDogrulamaGorunumModeli { Eposta = TempData.Peek(KodEpostasi) as string ?? "" });

    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> KodDogrula(KodDogrulamaGorunumModeli model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);
        var cikti = await kodlar.DogrulaAsync(model.Eposta, model.Kod, ct);
        if (!cikti.Basarili)
        {
            ModelState.AddModelError(nameof(model.Kod), cikti.Hata!);
            model.Kod = "";
            return View(model);
        }
        TempData[KodEpostasi] = model.Eposta.Trim().ToLowerInvariant();
        TempData[KodBelirteci] = cikti.Belirtec;
        TempData[KodIlkGiris] = cikti.IlkGiris;
        return RedirectToAction(nameof(SifreBelirle));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult SifreBelirle()
    {
        if (TempData.Peek(KodBelirteci) is not string || TempData.Peek(KodEpostasi) is not string eposta)
            return RedirectToAction(nameof(KodIste));
        return View(new SifreBelirlemeGorunumModeli { Eposta = eposta, IlkGiris = TempData.Peek(KodIlkGiris) as bool? ?? false });
    }

    [HttpPost, AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> SifreBelirle(SifreBelirlemeGorunumModeli model, CancellationToken ct)
    {
        if (TempData.Peek(KodBelirteci) is not string belirtec || TempData.Peek(KodEpostasi) is not string eposta)
            return RedirectToAction(nameof(KodIste));
        model.Eposta = eposta;
        model.IlkGiris = TempData.Peek(KodIlkGiris) as bool? ?? false;
        if (!ModelState.IsValid)
            return View(model);
        var cikti = await kodlar.SifreBelirleAsync(eposta, belirtec, model.YeniSifre, model.OnaylamaSifresi, ct);
        if (cikti.Durum != SifreBelirlemeDurumu.Basari)
        {
            if (cikti.Durum == SifreBelirlemeDurumu.GecersizBelirtec)
            {
                TempData.Remove(KodBelirteci);
                TempData.Bildirim(BildirimCesiti.Hata, cikti.Hata!);
                return RedirectToAction(nameof(KodIste));
            }
            ModelState.AddModelError(nameof(model.YeniSifre), cikti.Hata!);
            return View(model);
        }
        TempData.Remove(KodBelirteci);
        TempData.Remove(KodIlkGiris);
        TempData.Bildirim(BildirimCesiti.Basari, "Şifreniz kaydedildi. Yeni şifrenizle giriş yapabilirsiniz.");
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
        await OturumAcAsync(me.Id, me.Eposta ?? "", me.Ad ?? "", me.Roller, sifreDegistirmesiGerekir: false,
            await oturum.GuvenlikDamgasiAsync(me.Id, HttpContext.RequestAborted));
        TempData.Bildirim(BildirimCesiti.Basari, "Şifreniz değiştirildi.");
        // İlk girişte (henüz panel seçilmemişken) birden çok rolü olan kullanıcı çalışacağı paneli seçer.
        if (Paneller.Secili(HttpContext) is null
            && me.Roller.Count(r => r is nameof(KullaniciRolleri.Dekan) or nameof(KullaniciRolleri.BolumBaskani) or nameof(KullaniciRolleri.OgretimElemani)) > 1)
            return RedirectToAction("PanelSec", "Anasayfa");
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

    private Task OturumAcAsync(Guid id, string eposta, string ad, IEnumerable<string> roller, bool sifreDegistirmesiGerekir, string? damga)
    {
        var talepler = new List<Claim>
        {
            new(Talepler.Damga, damga ?? ""),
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
