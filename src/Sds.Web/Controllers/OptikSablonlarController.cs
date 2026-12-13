using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.OpticalTemplates;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

[Authorize(Policy = Politikalar.Dekan)]
public class OptikSablonlarController(OptikSablonServisi sablonlar) : Controller
{
    public async Task<IActionResult> Dizin(CancellationToken ct) => View(await sablonlar.ListeleAsync(ct));

    public IActionResult Olustur() => View("Form", new OptikSablonFormGorunumModeli(null));

    [HttpPost]
    public async Task<IActionResult> Olustur(OptikSablonIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", new OptikSablonFormGorunumModeli(null, istek));
        var olusturulan = await sablonlar.OlusturAsync(istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"\"{olusturulan.Ad}\" oluşturuldu. Örnek satırlarla deneyebilirsiniz.");
        return RedirectToAction(nameof(Onizleme), new { id = olusturulan.Id });
    }

    public async Task<IActionResult> Duzenle(Guid id, CancellationToken ct) =>
        View("Form", new OptikSablonFormGorunumModeli(await sablonlar.GetirAsync(id, ct), null, await sablonlar.SurumlerAsync(id, ct)));

    [HttpPost]
    public async Task<IActionResult> Duzenle(Guid id, OptikSablonIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", new OptikSablonFormGorunumModeli(await sablonlar.GetirAsync(id, ct), istek));
        await sablonlar.GuncelleAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Şablon güncellendi.");
        return RedirectToAction(nameof(Dizin));
    }

    [HttpPost]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await sablonlar.SilAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Şablon silindi.");
        return RedirectToAction(nameof(Dizin));
    }

    // Önizleme yalnızca Dekanlık Yönetimine açık; öğretim elemanları sınav ekranında şablonun okuduğu değerleri görür.
    public async Task<IActionResult> Onizleme(Guid id, CancellationToken ct) =>
        View(new OptikOnizlemeGorunumModeli(await sablonlar.GetirAsync(id, ct), 20, "", null));

    [HttpPost]
    public async Task<IActionResult> Onizleme(Guid id, int soruSayisi, string? dizeler, CancellationToken ct)
    {
        var sablon = await sablonlar.GetirAsync(id, ct);
        var satirlar = (dizeler ?? "").Replace("\r", "").Split('\n').Where(l => l.Trim().Length > 0).Take(20).ToList();
        if (satirlar.Count == 0 || soruSayisi is < 1 or > 200)
        {
            TempData.Bildirim(BildirimCesiti.Hata, "Soru sayısı 1-200 arasında olmalı ve en az bir satır girilmeli.");
            return View(new OptikOnizlemeGorunumModeli(sablon, soruSayisi, dizeler ?? "", null));
        }
        var sonuc = await sablonlar.OnizlemeAsync(id, new OptikOnizlemeIstegi { SoruSayisi = soruSayisi, Dizeler = satirlar }, ct);
        return View(new OptikOnizlemeGorunumModeli(sablon, soruSayisi, dizeler!, sonuc));
    }
}
