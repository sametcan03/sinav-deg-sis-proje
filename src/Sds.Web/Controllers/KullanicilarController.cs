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
    public async Task<IActionResult> Liste(string? arama, Guid? bolum, int sayfa, CancellationToken ct)
    {
        ViewData["Search"] = arama;
        ViewData["Bolum"] = bolum;
        return View(await kullanicilar.SayfaAsync(arama, bolum, sayfa, ct));
    }

    public async Task<IActionResult> Olustur(CancellationToken ct) =>
        View("Form", await FormAsync(null, null, null, ct));

    [HttpPost]
    public async Task<IActionResult> Olustur(KullaniciOlusturmaIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(null, istek, null, ct));
        var sonuc = await kullanicilar.OlusturAsync(istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari,
            $"{sonuc.Kullanici.Eposta} hesabı açıldı. Kişi giriş ekranındaki \"İlk giriş / Şifremi unuttum\" ile e-postasına gelen kodla şifresini belirler.");
        return RedirectToAction(nameof(Liste));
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
        return RedirectToAction(nameof(Liste));
    }

    [HttpPost]
    public async Task<IActionResult> SifreIptal(Guid id, CancellationToken ct)
    {
        await kullanicilar.SifreIptalEtAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Şifre iptal edildi. Kişi yeni şifresini e-posta koduyla belirleyecek.");
        return RedirectToAction(nameof(Duzenle), new { id });
    }

    private async Task<KullaniciFormGorunumModeli> FormAsync(
        KullaniciDto? kullanici, KullaniciOlusturmaIstegi? olusturma, KullaniciGuncellemeIstegi? guncelleme, CancellationToken ct) =>
        new(kullanici, await kullanicilar.AtanabilirBolumlerAsync(ct), kullanicilar.AtanabilirRoller(), olusturma, guncelleme);
}
