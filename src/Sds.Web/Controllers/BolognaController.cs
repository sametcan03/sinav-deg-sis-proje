using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Bologna;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Terms;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>"Bologna'dan Dersleri Getir": Bölüm Başkanlığı dosyayı yükler, değişiklikleri görür ve onaylar.</summary>
[Authorize(Policy = Politikalar.BolumBaskani)]
public class BolognaController(BolognaIceAktarmaServisi bologna, DersServisi dersler, AkademikDonemServisi donemler) : Controller
{
    public async Task<IActionResult> Dizin(CancellationToken ct) => View(await FormAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Onizleme(Guid bolumId, Guid akademikDonemId, IFormFile? dosya, CancellationToken ct)
    {
        if (dosya is null || dosya.Length == 0)
            throw new HataliIstekHatasi("Dosya seçilmedi.", "file");
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        var veri = tampon.ToArray();
        var onizleme = await bologna.OnizlemeAsync(bolumId, akademikDonemId, dosya.FileName, veri, ct);
        return View(new BolognaOnizlemeGorunumModeli(onizleme, dosya.FileName, Convert.ToBase64String(veri)));
    }

    [HttpPost]
    public async Task<IActionResult> Uygula(Guid bolumId, Guid akademikDonemId, string dosyaAdi, string veri, CancellationToken ct)
    {
        var sonuc = await bologna.UygulaAsync(bolumId, akademikDonemId, dosyaAdi, Convert.FromBase64String(veri), ct);
        TempData.Bildirim(BildirimCesiti.Basari,
            $"Bologna aktarımı uygulandı: {sonuc.DerslerOlusturulan} yeni ders, {sonuc.DerslerGuncellenen} güncellenen ders, " +
            $"{sonuc.CiktilarEklenen} yeni ve {sonuc.CiktilarGuncellenen} güncellenen öğrenme çıktısı" +
            (sonuc.CiktilarSurumlu > 0 ? $"; soruya bağlı {sonuc.CiktilarSurumlu} çıktının yeni sürümü açıldı (eski sınavlar eski sürümde)." : "."));
        return RedirectToAction("Index", "Courses");
    }

    private async Task<BolognaFormGorunumModeli> FormAsync(CancellationToken ct) =>
        new(await dersler.TanimlanabilirBolumlerAsync(ct),
            (await donemler.ListeleAsync(ct)).Where(t => t.Durum == nameof(DonemDurumu.Acik)).ToList());
}
