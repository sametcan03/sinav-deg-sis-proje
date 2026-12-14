using Sds.Application.Common;
using Sds.Application.Abstractions;
using Sds.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Organization;
using Sds.Application.Outcomes;
using Sds.Application.Terms;
using Sds.Application.Users;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Dersler: herkes kendi kapsamındaki dersleri görür; ders tanımlama ve öğretim elemanı atama bölümün Bölüm Başkanlığındadır.</summary>
public class DerslerController(
    DersServisi dersler, DersKapsami kapsam, CiktiServisi ciktilar, SinavServisi sinavlar,
    IServiceProvider servisler) : Controller
{
    public async Task<IActionResult> Liste(string? arama, CancellationToken ct)
    {
        var listeleme = await dersler.ListeleAsync(ct);
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var s = arama.Trim();
            listeleme = listeleme.Where(c => c.Kod.Contains(s, StringComparison.CurrentCultureIgnoreCase)
                                   || c.Ad.Contains(s, StringComparison.CurrentCultureIgnoreCase)).ToList();
        }
        ViewData["Search"] = arama;
        return View(listeleme);
    }

    public async Task<IActionResult> Ayrinti(Guid id, CancellationToken ct)
    {
        var ders = await dersler.GetirAsync(id, ct);
        var yonetmeYetkisi = await kapsam.YonetYetkisiAsync(id, ct);
        var acik = ders.DonemDurumu == nameof(DonemDurumu.Acik);
        var idareYetkisi = acik && await kapsam.IdareYetkisiAsync(id, ct);
        var sorumluMi = acik && await kapsam.SorumluMiAsync(id, ct);
        var ogretimElemanlari = idareYetkisi || sorumluMi ? await dersler.AtanabilirOgretimElemanlariAsync(id, ct) : [];
        // Bölüm Başkanlığı, sorumlu öğretim elemanı izin vermedikçe yalnız dersin tanımını ve atamalarını görür.
        if (!await kapsam.IcerikGorunurMuAsync(id, ct))
            return View(new DersAyrintiGorunumModeli(ders, false, idareYetkisi, false, [], [], ogretimElemanlari, IcerikGorunur: false));
        var tamamlanan = await sinavlar.TamamlananTurlerAsync(id, ct);
        var engeller = Enum.GetValues<SinavTuru>()
            .Select(t => (t, SinavServisi.SiraEngeli(t, tamamlanan)))
            .Where(x => x.Item2 is not null)
            .ToDictionary(x => x.t.ToString(), x => x.Item2!);
        return View(new DersAyrintiGorunumModeli(ders, yonetmeYetkisi, idareYetkisi, sorumluMi,
            await ciktilar.ListeleAsync(id, ct), await sinavlar.ListeleAsync(id, ct), ogretimElemanlari, engeller,
            (await servisler.GetRequiredService<DonemKarsilastirmaServisi>().KarsilastirAsync(id, ct)).Donemler,
            (await servisler.GetRequiredService<DonemRaporServisi>().KurAsync(id, ct)).Ogrenciler));
    }

    /// <summary>"Bölüm Başkanlığına Gönder" (yönerge §11).</summary>
    [HttpPost]
    public async Task<IActionResult> RaporuGonder(Guid id, CancellationToken ct)
    {
        await dersler.RaporuGonderAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Raporlar Bölüm Başkanlığına gönderildi; bölüm başkanı artık dersin sınavlarını, notlarını ve raporlarını görebilir.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    /// <summary>Sorumlu öğretim elemanı gönderimi geri çeker.</summary>
    [HttpPost]
    public async Task<IActionResult> RaporuGeriCek(Guid id, CancellationToken ct)
    {
        await dersler.RaporuGeriCekAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Gönderim geri çekildi; raporlar yeniden taslak ve bölüm başkanına görünmez.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    /// <summary>Bölüm Başkanlığı revizyon ister.</summary>
    [HttpPost]
    public async Task<IActionResult> RevizyonIste(Guid id, string? not, CancellationToken ct)
    {
        await dersler.RevizyonIsteAsync(id, not ?? string.Empty, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Revizyon istendi; raporlar öğretim elemanına döndü.");
        return RedirectToAction(nameof(Liste));
    }

    // ---------- Dönem değerlendirmesi ----------

    /// <summary>Soru bankası (7.4).</summary>
    public async Task<IActionResult> Banka(Guid id, CancellationToken ct) =>
        View(await servisler.GetRequiredService<SoruBankaServisi>().BankaAsync(id, ct));

    /// <summary>Önceki dönemlerle karşılaştırma (5.4).</summary>
    public async Task<IActionResult> Karsilastir(Guid id, Guid? donemId, CancellationToken ct) =>
        View(await servisler.GetRequiredService<DonemKarsilastirmaServisi>().KarsilastirAsync(id, ct, donemId));

    public async Task<IActionResult> Donem(Guid id, CancellationToken ct)
    {
        var rapor = await servisler.GetRequiredService<DonemRaporServisi>().KurAsync(id, ct);
        // Kapalı dönemde de sorumlu kalır; düzenleme yalnızca yönetebildiği (açık dönem) derste gösterilir.
        var duzenlemeYetkisi = await kapsam.YonetYetkisiAsync(id, ct) && await kapsam.SorumluMiAsync(id, ct);
        return View(new DonemSayfaGorunumModeli(rapor, duzenlemeYetkisi));
    }

    [HttpPost]
    public async Task<IActionResult> Agirliklar(Guid id, int vizeAgirligi, CancellationToken ct)
    {
        if (vizeAgirligi is < 0 or > 100)
            throw new HataliIstekHatasi("Vize ağırlığı 0 ile 100 arasında olmalı.", "midtermWeight");
        await dersler.VizeAgirligiAyarlaAsync(id, new DersAgirlikIstegi { VizeAgirligi = vizeAgirligi }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Sınav ağırlığı: vize %{vizeAgirligi}, final %{100 - vizeAgirligi}.");
        return RedirectToAction(nameof(Donem), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Plan(Guid id, Dictionary<string, string> agirliklar, Dictionary<string, int>? sayilar,
        bool gruplu, int? yariyilIci, CancellationToken ct)
    {
        // Ağırlık "24.5" ya da "24,5" gelebilir (§7 etkin ağırlık); kültürden bağımsız okunur.
        static decimal Sayi(string? s) =>
            decimal.TryParse((s ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : throw new HataliIstekHatasi($"Ağırlık sayı değil: {s}");
        var ders = await dersler.DegerlendirmePlaniAyarlaAsync(id, new DegerlendirmePlanIstegi
        {
            Bilesenler = agirliklar.Select(w => new PlanOgeDto(w.Key, Sayi(w.Value), sayilar?.GetValueOrDefault(w.Key, 1) ?? 1)).ToList(),
            YariyilIciAgirligi = gruplu ? yariyilIci ?? throw new HataliIstekHatasi("Yarıyıl içi grubunun ağırlığını girin.") : null
        }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Değerlendirme planı: {Ui.Plan(ders.Plan)}.");
        return Redirect(Url.Action(nameof(Ayrinti), new { id }) + "#plan");
    }

    /// <summary>5.3 Toplu rapor kimliksiz iner; kimlikli indirme açıkça istenir ve kayda geçer.</summary>
    private async Task<DonemRaporDto> IndirmeIcinDonemAsync(Guid id, bool kimlikli, string what, CancellationToken ct)
    {
        var rapor = await servisler.GetRequiredService<DonemRaporServisi>().KurAsync(id, ct);
        if (!kimlikli)
            return DonemRaporServisi.Anonimlestir(rapor);
        await servisler.GetRequiredService<Sds.Application.Audit.DisaaktarmaDenetimi>().KimlikliAsync("Course", id, what, ct);
        return rapor;
    }

    /// <summary>7.1 Dönem raporu (Word).</summary>
    public async Task<IActionResult> DonemWord(Guid id, bool kimlikli, CancellationToken ct)
    {
        var rapor = await IndirmeIcinDonemAsync(id, kimlikli, "dönem raporu (Word)", ct);
        var baytlar = servisler.GetRequiredService<IWordRaporCizicisi>().DonemRaporu(rapor, await DonemUstBilgisi(id, ct));
        return File(baytlar, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", ExcelFormlari.DosyaAdi($"{rapor.Ders.Kod}_Donem_Raporu.docx"));
    }

    public async Task<IActionResult> DonemExcel(Guid id, bool kimlikli, CancellationToken ct)
    {
        var rapor = await IndirmeIcinDonemAsync(id, kimlikli, "dönem analizi (Excel)", ct);
        var formlar = servisler.GetRequiredService<ExcelFormlari>();
        var baytlar = servisler.GetRequiredService<IExcelDisaAktarici>().DonemAnalizi(formlar.UstBilgi() with { Rapor = await DonemUstBilgisi(id, ct) }, rapor);
        return File(baytlar, ExcelFormlari.IcerikTuru, ExcelFormlari.DosyaAdi($"{rapor.Ders.Kod}_Donem_Analizi.xlsx"));
    }

    /// <summary>6.2 Dönem raporu (PDF).</summary>
    public async Task<IActionResult> DonemPdf(Guid id, bool kimlikli, CancellationToken ct)
    {
        var rapor = await IndirmeIcinDonemAsync(id, kimlikli, "dönem raporu (PDF)", ct);
        return BelgeDosyasi(RaporBelgeleri.Donem(await DonemUstBilgisi(id, ct), rapor), "pdf");
    }

    /// <summary>6.2 Ders öğrenme çıktısı raporu (PDF, Excel, Word).</summary>
    public async Task<IActionResult> CiktiDosyasi(Guid id, string bicim, CancellationToken ct)
    {
        var rapor = await servisler.GetRequiredService<DonemRaporServisi>().KurAsync(id, ct);
        return BelgeDosyasi(RaporBelgeleri.DersCiktilari(await DonemUstBilgisi(id, ct), rapor), bicim);
    }

    /// <summary>MÜDEK örnek kâğıtları (§6): her sınavın yüksek, orta ve düşük başarı gruplarından seçilen sayıda kâğıt.</summary>
    public async Task<IActionResult> Mudek(Guid id, CancellationToken ct, int yuksek = 1, int orta = 1, int dusuk = 1) =>
        View(await servisler.GetRequiredService<MudekOrnekServisi>().DersAsync(id, ct, yuksek, orta, dusuk));

    /// <summary>MÜDEK örnek kâğıtları (PDF, Excel, Word). Öğrenci kimliği içerdiği için indirme denetim kaydına yazılır.</summary>
    public async Task<IActionResult> MudekDosyasi(Guid id, string bicim, CancellationToken ct, int yuksek = 1, int orta = 1, int dusuk = 1)
    {
        var ornekler = await servisler.GetRequiredService<MudekOrnekServisi>().DersAsync(id, ct, yuksek, orta, dusuk);
        await servisler.GetRequiredService<Sds.Application.Audit.DisaaktarmaDenetimi>().KimlikliAsync("Course", id, $"MÜDEK örnek kâğıtları ({bicim})", ct);
        return BelgeDosyasi(MudekOrnekServisi.Belge(await DonemUstBilgisi(id, ct), ornekler), bicim);
    }

    private Task<RaporUstBilgiDto> DonemUstBilgisi(Guid dersId, CancellationToken ct) =>
        servisler.GetRequiredService<RaporUstBilgiServisi>().DersAsync(dersId, null, ct);

    private FileContentResult BelgeDosyasi(RaporBelgesi belge, string bicim)
    {
        var (baytlar, tur, ad) = RaporDosyasi.Ciz(servisler.GetRequiredService<IRaporBelgeCizicisi>(), belge, bicim);
        return File(baytlar, tur, ad);
    }

    [Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> Olustur(CancellationToken ct) =>
        View("Form", await FormAsync(null, null, ct));

    [HttpPost, Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> Olustur(DersIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(null, istek, ct));
        var olusturulan = await dersler.OlusturAsync(istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{olusturulan.Kod} dersi oluşturuldu.");
        return RedirectToAction(nameof(Ayrinti), new { id = olusturulan.Id });
    }

    [Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> Duzenle(Guid id, CancellationToken ct) =>
        View("Form", await FormAsync(await dersler.GetirAsync(id, ct), null, ct));

    [HttpPost, Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> Duzenle(Guid id, DersIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Form", await FormAsync(await dersler.GetirAsync(id, ct), istek, ct));
        await dersler.GuncelleAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Ders güncellendi.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    [HttpPost, Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await dersler.SilAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Ders silindi.");
        return RedirectToAction(nameof(Liste));
    }

    [HttpPost, Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> OgretimElemaniEkle(Guid id, Guid kullaniciId, DersRolu rol, CancellationToken ct)
    {
        await dersler.OgretimElemaniEkleAsync(id, kullaniciId, ct, rol);
        TempData.Bildirim(BildirimCesiti.Basari, rol == DersRolu.Yardimci ? "Yardımcı öğretim elemanı atandı." : "Sorumlu öğretim elemanı atandı.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    [HttpPost, Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> OgretimElemaniKaldir(Guid id, Guid kullaniciId, CancellationToken ct)
    {
        await dersler.OgretimElemaniKaldirAsync(id, kullaniciId, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Atama kaldırıldı.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    /// <summary>Sorumlu öğretim elemanı yardımcı atar (yetki serviste).</summary>
    [HttpPost]
    public async Task<IActionResult> YardimciEkle(Guid id, Guid kullaniciId, CancellationToken ct)
    {
        await dersler.YardimciEkleAsync(id, kullaniciId, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Yardımcı öğretim elemanı atandı.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    /// <summary>Yardımcının yetkisini kaldırır: sorumlu öğretim elemanı ya da Bölüm Başkanlığı.</summary>
    [HttpPost]
    public async Task<IActionResult> YardimciKaldir(Guid id, Guid kullaniciId, CancellationToken ct)
    {
        await dersler.YardimciKaldirAsync(id, kullaniciId, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Yardımcının yetkisi kaldırıldı.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    private async Task<DersFormGorunumModeli> FormAsync(DersDto? ders, DersIstegi? gonderilen, CancellationToken ct)
    {
        var donemler = (await servisler.GetRequiredService<AkademikDonemServisi>().ListeleAsync(ct))
            .Where(t => t.Durum == nameof(DonemDurumu.Acik) || t.Id == ders?.AkademikDonemId)
            .ToList();
        return new DersFormGorunumModeli(ders, await dersler.TanimlanabilirBolumlerAsync(ct), donemler, gonderilen);
    }
}
