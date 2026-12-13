using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Organization;
using Sds.Application.Users;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

[Authorize(Policy = Politikalar.HesapYoneticisi)]
public class KullanicilarController(KullaniciServisi kullanicilar) : Controller
{
    public async Task<IActionResult> Dizin(string? arama, CancellationToken ct)
    {
        ViewData["Search"] = arama;
        return View(await kullanicilar.ListeleAsync(arama, ct));
    }

    public async Task<IActionResult> Olustur(CancellationToken ct) =>
        View("Form", await FormAsync(null, null, null, ct));

    [HttpPost]
    public async Task<IActionResult> Olustur(KullaniciOlusturmaIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(null, istek, null, ct));
        var sonuc = await kullanicilar.OlusturAsync(istek, ct);
        // Geçici şifre yalnızca bu yanıtta görünür; yönlendirme yapılmaz ki adres çubuğunda/geçmişte kalmasın.
        return View("Password", new GeciciSifreGorunumModeli(sonuc.Kullanici, sonuc.GeciciSifre, YeniMi: true));
    }

    public async Task<IActionResult> Duzenle(Guid id, CancellationToken ct) =>
        View("Form", await FormAsync(await kullanicilar.GetirAsync(id, ct), null, null, ct));

    [HttpPost]
    public async Task<IActionResult> Duzenle(Guid id, KullaniciGuncellemeIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(await kullanicilar.GetirAsync(id, ct), null, istek, ct));
        await kullanicilar.GuncelleAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Kullanıcı güncellendi.");
        return RedirectToAction(nameof(Dizin));
    }

    [HttpPost]
    public async Task<IActionResult> SifreSifirla(Guid id, CancellationToken ct)
    {
        var sonuc = await kullanicilar.SifreSifirlaAsync(id, ct);
        return View("Password", new GeciciSifreGorunumModeli(await kullanicilar.GetirAsync(id, ct), sonuc.GeciciSifre, YeniMi: false));
    }

    private async Task<KullaniciFormGorunumModeli> FormAsync(
        KullaniciDto? kullanici, KullaniciOlusturmaIstegi? olusturma, KullaniciGuncellemeIstegi? guncelleme, CancellationToken ct) =>
        new(kullanici, await kullanicilar.AtanabilirBolumlerAsync(ct), kullanicilar.AtanabilirRoller(), olusturma, guncelleme);
}
