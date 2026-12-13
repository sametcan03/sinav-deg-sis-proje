using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Outcomes;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;

namespace Sds.Web.Controllers;

/// <summary>Ders kazanımları. Yetki kuralları (derse atanmış öğretim elemanı) serviste uygulanır.</summary>
public class CiktilarController(CiktiServisi ciktilar, DersServisi dersler) : Controller
{
    [HttpPost]
    public async Task<IActionResult> Olustur(Guid dersId, OgrenmeCiktiIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return HatalarlaDon(dersId);
        var olusturulan = await ciktilar.OlusturAsync(dersId, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{olusturulan.Kod} eklendi.");
        return DerseDon(dersId);
    }

    public async Task<IActionResult> Duzenle(Guid dersId, Guid id, CancellationToken ct)
    {
        var ders = await dersler.GetirAsync(dersId, ct);
        var cikti = (await ciktilar.ListeleAsync(dersId, ct)).FirstOrDefault(o => o.Id == id)
            ?? throw new BulunamadiHatasi("Kazanım bulunamadı.");
        return View(new CiktiDuzenlemeGorunumModeli(dersId, $"{ders.Kod} · {ders.Ad}", cikti));
    }

    [HttpPost]
    public async Task<IActionResult> Duzenle(Guid dersId, Guid id, OgrenmeCiktiIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return HatalarlaDon(dersId);
        await ciktilar.GuncelleAsync(dersId, id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Kazanım güncellendi.");
        return DerseDon(dersId);
    }

    [HttpPost]
    public async Task<IActionResult> Sil(Guid dersId, Guid id, CancellationToken ct)
    {
        await ciktilar.SilAsync(dersId, id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Kazanım silindi.");
        return DerseDon(dersId);
    }

    [HttpPost]
    public async Task<IActionResult> IceAktar(Guid dersId, CiktiIceAktarmaIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return HatalarlaDon(dersId);
        Rapor(await ciktilar.IceAktarAsync(dersId, Normallestir(istek.Degistirme, istek.Kaynak, istek.Metin), ct));
        return DerseDon(dersId);
    }

    [HttpPost]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> DosyaIceAktar(Guid dersId, IFormFile? dosya, bool degistirme, CiktiKaynagi kaynak, CancellationToken ct)
    {
        if (dosya is null || dosya.Length == 0)
        {
            TempData.Bildirim(BildirimCesiti.Hata, "Bir dosya seçin.");
            return DerseDon(dersId);
        }
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        Rapor(await ciktilar.DosyaIceAktarAsync(dersId, dosya.FileName, tampon.ToArray(), degistirme,
            kaynak == 0 ? CiktiKaynagi.Elle : kaynak, ct));
        return DerseDon(dersId);
    }

    private static CiktiIceAktarmaIstegi Normallestir(bool degistirme, CiktiKaynagi kaynak, string metin) =>
        new() { Metin = metin, Degistirme = degistirme, Kaynak = kaynak == 0 ? CiktiKaynagi.Elle : kaynak };

    private void Rapor(CiktiIceAktarmaSonucDto sonuc) =>
        TempData.Bildirim(BildirimCesiti.Basari,
            $"İçe aktarıldı: {sonuc.Olusturulan} yeni, {sonuc.Guncellenen} güncellendi" +
            (sonuc.Silinen > 0 ? $", {sonuc.Silinen} silindi." : "."));

    private IActionResult HatalarlaDon(Guid dersId)
    {
        TempData.Bildirim(BildirimCesiti.Hata, string.Join("\n", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Distinct()));
        return DerseDon(dersId);
    }

    /// <summary>Formda "returnUrl" varsa (ör. sınav sihirbazı) oraya, yoksa ders sayfasına döner.</summary>
    private IActionResult DerseDon(Guid dersId) =>
        this.VeyaDon(RedirectToAction("Details", "Courses", new { id = dersId }));
}
