using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Users;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Şifre sıfırlama talepleri (Dekanlık Yönetimi ve Bölüm Başkanlığı, kendi kapsamlarında).</summary>
[Authorize(Policy = Politikalar.HesapYoneticisi)]
public class SifreSifirlamalarController(SifreSifirlamaIstekServisi sifirlarma) : Controller
{
    public async Task<IActionResult> Liste(SifirlamaIstekDurumu? durum, CancellationToken ct)
    {
        ViewData["Status"] = durum;
        return View(await sifirlarma.ListeleAsync(durum, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Onayla(Guid id, CancellationToken ct)
    {
        var sonuc = await sifirlarma.OnaylaAsync(id, ct);
        // Geçici şifre yalnızca bu yanıtta gösterilir (yönlendirme yapılmaz).
        return View("~/Views/Kullanicilar/Sifre.cshtml", new GeciciSifreGorunumModeli(sonuc.Kullanici, sonuc.GeciciSifre, YeniMi: false, IstektenOlustur: true));
    }

    [HttpPost]
    public async Task<IActionResult> Reddet(Guid id, CancellationToken ct)
    {
        var istek = await sifirlarma.ReddetAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{istek.KullaniciTamAd} kullanıcısının talebi reddedildi.");
        return RedirectToAction(nameof(Liste));
    }
}
