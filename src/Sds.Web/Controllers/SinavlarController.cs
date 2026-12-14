using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.OpticalTemplates;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>
/// Sınav iş akışı: sınav ve sorular, cevap anahtarı, optik veri, sonuçlar, kazanım eşleştirme ve rapor.
/// Görme ve değiştirme yetkileri servis katmanında uygulanır (derse atanmış öğretim elemanı değiştirir).
/// </summary>
public class SinavlarController(
    SinavServisi sinavlar,
    DersServisi dersler,
    DersKapsami kapsam,
    OptikSablonServisi sablonlar,
    CevapAnahtarServisi cevapAnahtarlari,
    OptikIceAktarmaServisi optikIceAktarma,
    SonucServisi sonuclar,
    SinavKagitServisi kagitlar,
    CiktiEslestirmeServisi eslestirme,
    CiktiServisi ciktilar,
    RaporServisi raporlar,
    IRaporPdfCizicisi pdf,
    IAiIstemcisi ai,
    IExcelDisaAktarici excel,
    ExcelFormlari formlar,
    PuanTabloServisi tablo,
    CevapAnahtarAyristirmaServisi ayristirici,
    Sds.Application.Improvements.IyilestirmeServisi iyilestirmeler) : Controller
{
    private const string SonucIceAktarmaAnahtari = "optical-import";

    // ---------- Liste ve oluşturma ----------

    public async Task<IActionResult> Liste(SinavDurumu? durum, CancellationToken ct)
    {
        var listeleme = await sinavlar.ListeleAsync(null, ct);
        if (durum is { } s)
            listeleme = listeleme.Where(e => e.Durum == s.ToString()).ToList();
        ViewData["Status"] = durum;
        return View(listeleme);
    }

    public async Task<IActionResult> Olustur(Guid? dersId, CancellationToken ct) =>
        View(await FormAsync(null, null, dersId, ct));

    [HttpPost]
    public async Task<IActionResult> Olustur(SinavOlusturmaIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(await FormAsync(null, istek, istek.DersId, ct));
        var olusturulan = await sinavlar.OlusturAsync(istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Sınav oluşturuldu." + (olusturulan.SorularHazir
            ? " Sorular ve puanlar otomatik oluşturuldu."
            : " Soru puanlarını girmeyi unutmayın."));
        return RedirectToAction(nameof(Ayrinti), new { id = olusturulan.Id });
    }

    // ---------- Genel ----------

    public async Task<IActionResult> Ayrinti(Guid id, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        return View(new SinavAyrintiGorunumModeli(sinav, await FormAsync(sinav, null, sinav.DersId, ct)));
    }

    [HttpPost]
    public async Task<IActionResult> Duzenle(Guid id, SinavIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BildirimHatalari(id);
        await sinavlar.GuncelleAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Sınav bilgileri kaydedildi.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Sorular(Guid id, SinavSorulariIstegi istek, CancellationToken ct)
    {
        await sinavlar.SorularAyarlaAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Sorular kaydedildi.");
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> DurumDegistir(Guid id, string islem, string? basvuru, CancellationToken ct)
    {
        string mesaj;
        switch (islem)
        {
            case "complete":
                await sinavlar.TamamlaAsync(id, ct);
                mesaj = "Sınav tamamlandı.";
                break;
            case "reopen":
                await sinavlar.YenidenAcAsync(id, ct);
                mesaj = "Sınav taslağa döndürüldü.";
                break;
            case "lock":
                await sinavlar.KilitleAsync(id, ct);
                mesaj = "Sınav kilitlendi; artık değiştirilemez.";
                break;
            case "unlock":
                await sinavlar.KilidiAcAsync(id, ct);
                mesaj = "Kilit açıldı.";
                break;
            case "archive":
                if (string.IsNullOrWhiteSpace(basvuru))
                    throw new HataliIstekHatasi("Arşiv referansı girilmeli.");
                await sinavlar.ArsivAsync(id, new ArsivSinavIstegi { Basvuru = basvuru }, ct);
                mesaj = "Sınav arşivlendi.";
                break;
            default:
                throw new HataliIstekHatasi("Geçersiz işlem.");
        }
        TempData.Bildirim(BildirimCesiti.Basari, mesaj);
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        await sinavlar.SilAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"\"{sinav.Ad}\" silindi.");
        return RedirectToAction("Ayrinti", "Dersler", new { id = sinav.DersId });
    }

    // ---------- Cevap anahtarı ----------

    public async Task<IActionResult> CevapAnahtari(Guid id, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        var anahtarlar = (await cevapAnahtarlari.ListeleAsync(id, ct)).ToDictionary(k => k.Kitapcik);
        var secenekSayisi = sinav.OptikSablonId is { } t ? (await sablonlar.GetirAsync(t, ct)).SecenekSayisi : 5;
        var kitapciklar = Enumerable.Range(0, sinav.KitapcikSayisi).Select(i => ((char)('A' + i)).ToString()).ToList();
        return View(new CevapAnahtarSayfaGorunumModeli(sinav, kitapciklar, anahtarlar, secenekSayisi, await sonuclar.KayitlarListeleAsync(id, null, ct),
            await ayristirici.GetirAsync(id, ct), ai.YapilandirildiMi));
    }

    // ---------- 4.1 Soru dosyasından anahtar ayrıştırma ----------

    [HttpPost]
    public async Task<IActionResult> AnahtarAyristir(Guid id, bool taranmisOnaylamaBelgesi, CancellationToken ct)
    {
        Sds.Application.Mapping.CevapAnahtarTaslakDto taslak;
        try { taslak = await ayristirici.AyristirAsync(id, taranmisOnaylamaBelgesi, ct); }
        catch (Sds.Application.Common.AiOnayGerekliHatasi ex)
        {
            // 4.3 Taranmış PDF: öğretim elemanının onayı istenir (formda onay kutusu çıkar).
            TempData.Bildirim(BildirimCesiti.Bilgi, ex.Message);
            TempData["ScanConfirm"] = true;
            return RedirectToAction(nameof(CevapAnahtari), new { id });
        }
        TempData.Bildirim(taslak.Uyarilar.Count > 0 ? BildirimCesiti.Bilgi : BildirimCesiti.Basari,
            "Soru dosyası ayrıştırıldı; anahtar onaylanana kadar kesinleşmez." + (taslak.Uyarilar.Count > 0 ? " " + taslak.Uyarilar[0] : ""));
        return RedirectToAction(nameof(CevapAnahtari), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> AnahtarTaslagiDuzenle(Guid id, Dictionary<int, string?> cevaplar, Dictionary<int, decimal?> puan,
        Dictionary<int, string?>? secenekler, string? onaylama, CancellationToken ct)
    {
        await ayristirici.GuncelleAsync(id, new CevapAnahtarTaslakIstegi
        {
            Sorular = cevaplar.Select(a => new TaslakSoruDuzenlemesi
            {
                Numara = a.Key, Cevap = a.Value, Puan = puan.GetValueOrDefault(a.Key),
                Secenekler = secenekler?.GetValueOrDefault(a.Key) is { } o ? o.Split('|', StringSplitOptions.TrimEntries).ToList() : null
            }).ToList()
        }, ct);
        if (onaylama is not null)
        {
            await ayristirici.OnaylaAsync(id, ct);
            TempData.Bildirim(BildirimCesiti.Basari, "Taslak onaylandı; A kitapçığının cevap anahtarı kaydedildi.");
        }
        else
            TempData.Bildirim(BildirimCesiti.Basari, "Taslak düzeltmesi kaydedildi.");
        return RedirectToAction(nameof(CevapAnahtari), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> CevapAnahtari(Guid id, string kitapcik, CevapAnahtarFormu form, Guid? optikKayitId, CancellationToken ct)
    {
        List<int>? sira = null;
        if (!string.IsNullOrWhiteSpace(form.SoruSirasi))
        {
            var parcalar = form.SoruSirasi.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries);
            sira = parcalar.Select(p => int.TryParse(p, out var n) ? n : throw new HataliIstekHatasi($"Soru sırasında geçersiz değer: {p}")).ToList();
        }
        var kaydedilen = await cevapAnahtarlari.AyarlaAsync(id, kitapcik,
            new CevapAnahtarIstegi { Cevaplar = form.Cevaplar.Select(a => a ?? "").ToList(), SoruSirasi = sira }, ct);
        // Anahtar, öğrenci numarası olmayan bir optik satırdan (cevap anahtarı formu) seçildiyse o satır puanlamadan çıkarılır.
        if (optikKayitId is { } kayitId)
        {
            var kayit = (await sonuclar.KayitlarListeleAsync(id, null, ct)).FirstOrDefault(r => r.Id == kayitId);
            if (kayit is { OgrenciId: null } && kayit.EslestirmeDurumu != nameof(EslestirmeDurumu.Yoksayilan))
                await sonuclar.KayitEslestirAsync(id, kayitId, new OptikKayitEslestirmeIstegi { Yoksayma = true }, ct);
        }
        var iptal = kaydedilen.Cevaplar.Count(a => a.Length == 0);
        TempData.Bildirim(BildirimCesiti.Basari, $"{kaydedilen.Kitapcik} kitapçığının cevap anahtarı kaydedildi." +
            (iptal > 0 ? $" {iptal} soru iptal (boş) olarak işaretli." : ""));
        return this.VeyaDon(RedirectToAction(nameof(CevapAnahtari), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> CevapAnahtariSil(Guid id, string kitapcik, CancellationToken ct)
    {
        await cevapAnahtarlari.SilAsync(id, kitapcik, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{kitapcik} kitapçığının cevap anahtarı silindi.");
        return this.VeyaDon(RedirectToAction(nameof(CevapAnahtari), new { id }));
    }

    // ---------- Optik veri ----------

    public async Task<IActionResult> Optik(Guid id, EslestirmeDurumu? durum, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        var son = TempData[SonucIceAktarmaAnahtari] is string json ? JsonSerializer.Deserialize<OptikIceAktarmaSonucDto>(json) : null;
        return View(new OptikSayfaGorunumModeli(sinav, await sonuclar.KayitlarListeleAsync(id, durum, ct), durum, son));
    }

    [HttpPost]
    [RequestSizeLimit(OptikIceAktarmaServisi.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<IActionResult> Optik(Guid id, IFormFile? dosya, CancellationToken ct)
    {
        if (dosya is null || dosya.Length == 0)
        {
            TempData.Bildirim(BildirimCesiti.Hata, "Bir optik dosya seçin.");
            return this.VeyaDon(RedirectToAction(nameof(Optik), new { id }));
        }
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        var sonuc = await optikIceAktarma.IceAktarAsync(id, dosya.FileName, dosya.ContentType, tampon.ToArray(), ct);
        TempData[SonucIceAktarmaAnahtari] = JsonSerializer.Serialize(sonuc);
        TempData.Bildirim(BildirimCesiti.Basari, $"{sonuc.SatirSayisi} satır okundu, {sonuc.NotlananSayi} öğrenci puanlandı.");
        return this.VeyaDon(RedirectToAction(nameof(Optik), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> KayitEslestir(Guid id, Guid kayitId, OptikKayitEslestirmeIstegi istek, CancellationToken ct)
    {
        var kayit = await sonuclar.KayitEslestirAsync(id, kayitId, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, istek.Yoksayma
            ? $"Satır {kayit.SatirNumarasi} puanlamadan çıkarıldı."
            : $"Satır {kayit.SatirNumarasi}, {kayit.OgrenciNo} ile eşleştirildi ve puanlandı.");
        return this.VeyaDon(RedirectToAction(nameof(Optik), new { id }));
    }

    /// <summary>Optikte okunmayan öğrencinin cevapları ekrandan girilir.</summary>
    [HttpPost]
    public async Task<IActionResult> ElleCevaplar(Guid id, ElleCevapIstegi istek, CancellationToken ct)
    {
        var kayit = await sonuclar.ElleKayitEkleAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{kayit.OgrenciNo} {kayit.OgrenciAdi} için cevaplar girildi ve puanlandı.");
        return this.VeyaDon(RedirectToAction(nameof(Optik), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> ElleCevaplariSil(Guid id, Guid kayitId, CancellationToken ct)
    {
        var kayit = await sonuclar.KayitSifirlaAsync(id, kayitId, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{kayit.HamOgrenciNo} için ekrandan girilen cevaplar silindi.");
        return this.VeyaDon(RedirectToAction(nameof(Optik), new { id }));
    }

    // ---------- Puan tablosu (açık uçlu ve karma) ----------

    public async Task<IActionResult> Puanlar(Guid id, CancellationToken ct) =>
        View(new PuanTabloSayfaGorunumModeli(await sinavlar.GetirAsync(id, ct), await tablo.GetirAsync(id, ct)));

    /// <summary>Tablo: s[öğrenciId] = virgülle değil, soru sırasıyla ayrı alanlar (s[öğrenci][i]); boş = girilmedi.</summary>
    [HttpPost]
    public async Task<IActionResult> Puanlar(Guid id, Dictionary<Guid, List<string?>> s, string? gerekce, CancellationToken ct)
    {
        var satirlar = s.Select(kv => new PuanTabloSatirIstegi
        {
            OgrenciId = kv.Key,
            Puanlar = kv.Value.Select(v => SayfaTablosu.DeneAyristirPuan(v ?? "", out var x) ? x
                : throw new HataliIstekHatasi($"Geçersiz puan: {v}")).ToList()
        }).ToList();
        var degisen = await tablo.KaydetAsync(id, new PuanTabloIstegi { Satirlar = satirlar, Gerekce = gerekce }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, degisen == 0 ? "Puanlar kaydedildi." : $"Puanlar kaydedildi; {degisen} değişiklik geçmişe yazıldı.");
        return RedirectToAction(nameof(Puanlar), new { id });
    }

    /// <summary>Açık uçlu (karmada açık uçlu kısım) puanlarını Excel'den yükler (3.4); değişiklik varsa gerekçe zorunlu.</summary>
    [HttpPost]
    [RequestSizeLimit(SayfaTablosu.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<IActionResult> AcikPuanlariYukle(Guid id, IFormFile? dosya, string? gerekce, CancellationToken ct)
    {
        if (dosya is null || dosya.Length == 0)
            throw new HataliIstekHatasi("Not dosyası (.xlsx) seçin.");
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        var sonuc = await HttpContext.RequestServices.GetRequiredService<AcikBitenPuanServisi>()
            .IceAktarAsync(id, dosya.FileName, dosya.ContentType, tampon.ToArray(), gerekce, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{sonuc.SatirSayisi} satır okundu, {sonuc.NotlananSayi} öğrencinin puanı yüklendi." +
            (sonuc.Uyarilar.Count > 0 ? " " + string.Join(" ", sonuc.Uyarilar.Take(3)) : ""));
        return RedirectToAction(nameof(Puanlar), new { id });
    }

    /// <summary>Cevap anahtarını eski bir sürüme döndürür (3.5).</summary>
    [HttpPost]
    public async Task<IActionResult> AnahtarGeriYukle(Guid id, string kitapcik, int surum, CancellationToken ct)
    {
        await cevapAnahtarlari.SurumGeriYukleAsync(id, kitapcik, surum, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{kitapcik} kitapçığı v{surum} cevaplarına döndü (yeni sürüm olarak kaydedildi).");
        return RedirectToAction(nameof(Gecmis), new { id });
    }

    /// <summary>Cevap anahtarı sürümleri ve puan değişikliği geçmişi.</summary>
    public async Task<IActionResult> Gecmis(Guid id, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        var surumler = sinav.Bicim == nameof(SinavBicimi.AcikBiten) ? [] : await cevapAnahtarlari.SurumlerAsync(id, ct);
        return View(new SinavGecmisGorunumModeli(sinav, surumler, await tablo.GecmisAsync(id, ct)));
    }

    /// <summary>Öğrenci bazında çıktı başarısı ve örnek kâğıtlar (5.2, 5.3). anonim=true: toplu rapor görünümü.</summary>
    public async Task<IActionResult> Ogrenciler(Guid id, bool anonim, CancellationToken ct) =>
        View(new OgrenciAnalizSayfaGorunumModeli(await sinavlar.GetirAsync(id, ct), await raporlar.OgrenciAnaliziKurAsync(id, anonim, ct)));

    // ---------- Sonuçlar ----------

    public async Task<IActionResult> Sonuclar(Guid id, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        var rapor = await raporlar.KurAsync(id, ct);
        return View(new SonuclarSayfaGorunumModeli(sinav, await sonuclar.ListeleAsync(id, ct), rapor.Ozet));
    }

    public async Task<IActionResult> Sonuc(Guid id, Guid sonucId, CancellationToken ct) =>
        View(new SonucAyrintiGorunumModeli(await sinavlar.GetirAsync(id, ct), await sonuclar.GetirAsync(id, sonucId, ct),
            await raporlar.OgrenciCiktilariAsync(id, sonucId, ct)));

    [HttpPost]
    public async Task<IActionResult> YenidenNotla(Guid id, CancellationToken ct)
    {
        var ozet = await sonuclar.YenidenNotlaAsync(id, ct);
        TempData.Bildirim(ozet.Uyarilar.Count == 0 ? BildirimCesiti.Basari : BildirimCesiti.Bilgi,
            $"{ozet.NotlananSayi} öğrenci yeniden puanlandı." +
            (ozet.Uyarilar.Count > 0 ? "\n" + string.Join("\n", ozet.Uyarilar.Take(10)) : ""));
        return RedirectToAction(nameof(Sonuclar), new { id });
    }

    // ---------- Kazanım eşleştirme ----------

    public async Task<IActionResult> Eslestirme(Guid id, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        SinavKagitDto? kagit = null;
        try
        {
            kagit = await kagitlar.GetirAsync(id, ct);
        }
        catch (BulunamadiHatasi)
        {
        }
        return View(new EslestirmeSayfaGorunumModeli(sinav, await eslestirme.GetirAsync(id, ct), kagit, await ciktilar.ListeleAsync(sinav.DersId, ct)));
    }

    [HttpPost]
    [RequestSizeLimit(SinavKagitServisi.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<IActionResult> Kagit(Guid id, IFormFile? dosya, string? metin, string? donusUrl, bool onerme, CancellationToken ct)
    {
        var geri = Url.IsLocalUrl(donusUrl) ? donusUrl! : Url.Action(nameof(Eslestirme), new { id })!;
        SinavKagitDto kagit;
        if (dosya is { Length: > 0 })
        {
            using var tampon = new MemoryStream();
            await dosya.CopyToAsync(tampon, ct);
            kagit = await kagitlar.DosyaYukleAsync(id, dosya.FileName, tampon.ToArray(), ct);
        }
        else if (!string.IsNullOrWhiteSpace(metin))
            kagit = await kagitlar.MetinAyarlaAsync(id, new SinavKagitMetinIstegi { Metin = metin }, ct);
        else
        {
            TempData.Bildirim(BildirimCesiti.Hata, "Bir dosya seçin ya da soruların metnini yapıştırın.");
            return Redirect(geri);
        }
        TempData.Bildirim(BildirimCesiti.Basari, kagit.AyristirilanSoruSayisi > 0
            ? $"Sınav kağıdı kaydedildi; {kagit.AyristirilanSoruSayisi} soru okundu."
            : "Sınav kağıdı kaydedildi, ancak numaralı soru bulunamadı (\"1.\", \"2)\" gibi). Yapay zeka eşleştirmesi yine de kağıdı kullanır.");
        // Kağıt yüklenir yüklenmez yapay zekâ eşleştirmesi istenebilir (sihirbaz 5. adım).
        if (onerme)
            return await Oner(id, false, false, geri, ct);
        return Redirect(geri);
    }

    [HttpPost]
    public async Task<IActionResult> KagitSil(Guid id, CancellationToken ct)
    {
        await kagitlar.SilAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Sınav kağıdı silindi.");
        return this.VeyaDon(RedirectToAction(nameof(Eslestirme), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> Oner(Guid id, bool uzerineYazmaKonulari, bool taranmisOnaylamaBelgesi, string? donusUrl, CancellationToken ct)
    {
        var geri = Url.IsLocalUrl(donusUrl) ? donusUrl! : Url.Action(nameof(Eslestirme), new { id })!;
        SinavEslestirmeDto sonuc;
        try
        {
            sonuc = await eslestirme.OnerAsync(id, new EslestirmeOnermeIstegi
                { UzerineYazmaKonulari = uzerineYazmaKonulari, TaranmisOnaylamaBelgesi = taranmisOnaylamaBelgesi }, ct);
        }
        catch (Sds.Application.Common.AiOnayGerekliHatasi ex)
        {
            TempData.Bildirim(BildirimCesiti.Bilgi, ex.Message);
            TempData["ScanConfirm"] = true;
            return Redirect(geri);
        }
        catch (Sds.Application.Common.UygulamaHatasi ex) when (ex is Sds.Application.Common.HataliIstekHatasi or Sds.Application.Common.ServisUlasilamazHatasi)
        {
            TempData.Bildirim(BildirimCesiti.Hata, ex.Message);
            return Redirect(geri);
        }
        TempData.Bildirim(BildirimCesiti.Basari, sonuc.OnerilenSayi > 0
            ? $"Yapay zeka {sonuc.OnerilenSayi} eşleştirme önerdi. Kesikli çerçeveli kutuları kontrol edip kaydedin."
            : "Yapay zeka yeni bir eşleştirme önermedi; onaylı eşleştirmeler korunur.");
        return Redirect(geri);
    }

    [HttpPost]
    public async Task<IActionResult> TumOnayla(Guid id, CancellationToken ct)
    {
        await eslestirme.TumOnaylaAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Tüm öneriler onaylandı.");
        return this.VeyaDon(RedirectToAction(nameof(Eslestirme), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> SoruCiktilari(Guid id, int numara, List<Guid>? ciktiIdler, string? konu,
        Guid? birincil, Dictionary<Guid, decimal>? agirliklar, CancellationToken ct)
    {
        // Seçilen çıktılar değiştiyse eski paylar geçersizdir: eşit bölünür (4.2).
        var idler = ciktiIdler ?? [];
        var ayniSet = agirliklar is { Count: > 1 } && agirliklar.Keys.ToHashSet().SetEquals(idler);
        await eslestirme.SoruCiktilariAyarlaAsync(id, numara, new SoruCiktilariIstegi
        {
            CiktiIdler = idler, Konu = konu ?? "",
            BirincilCiktiId = birincil is { } p && idler.Contains(p) ? p : null,
            Agirliklar = ayniSet && agirliklar!.Values.Distinct().Count() > 1 ? agirliklar : null
        }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{numara}. sorunun kazanımları kaydedildi.");
        return Redirect(Url.Action(nameof(Eslestirme), new { id }) + $"#q{numara}");
    }

    /// <summary>Tek bir yapay zekâ önerisini kabul eder ya da siler (4.2).</summary>
    [HttpPost]
    public async Task<IActionResult> OneriKararVer(Guid id, int numara, Guid ciktiId, bool kabulEtme, CancellationToken ct)
    {
        await eslestirme.OneriKararVerAsync(id, numara, ciktiId, kabulEtme, ct);
        TempData.Bildirim(BildirimCesiti.Basari, kabulEtme ? $"{numara}. sorunun önerisi kabul edildi." : $"{numara}. sorunun önerisi silindi.");
        return Redirect(Url.Action(nameof(Eslestirme), new { id }) + $"#q{numara}");
    }

    // ---------- Rapor ----------

    public async Task<IActionResult> Rapor(Guid id, CancellationToken ct) =>
        View(new RaporSayfaGorunumModeli(await sinavlar.GetirAsync(id, ct), await raporlar.KurAsync(id, ct), ai.YapilandirildiMi,
            await iyilestirmeler.ListeleAsync(id, ct),
            await HttpContext.RequestServices.GetRequiredService<SoruBankaServisi>().SinavGecmisiAsync(id, ct)));

    /// <summary>İyileştirme önerisine karar (6.1).</summary>
    [HttpPost]
    public async Task<IActionResult> Iyilestirme(Guid id, Guid islemId, string karar, string? metin, string? not, CancellationToken ct)
    {
        await iyilestirmeler.KararVerAsync(id, islemId, new Sds.Application.Improvements.IyilestirmeKararIstegi
            { Karar = karar, Metin = metin, Not = not }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, karar switch { "Accept" => "Öneri kabul edildi.", "Edit" => "Öneri düzenlenerek kabul edildi.", _ => "Öneri reddedildi." });
        return Redirect(Url.Action(nameof(Rapor), new { id }) + "#improvements");
    }

    /// <summary>Öğretim elemanının kendi değerlendirmesi (6.1).</summary>
    [HttpPost]
    public async Task<IActionResult> KendiDegerlendirme(Guid id, string metin, string? dayanak, int? ciktiNumarasi, string? sorular, CancellationToken ct)
    {
        await iyilestirmeler.KendiEkleAsync(id, new Sds.Application.Improvements.KendiDegerlendirmeIstegi
        {
            Metin = metin ?? "", Dayanak = dayanak, CiktiNumarasi = ciktiNumarasi,
            SoruNumaralari = (sorular ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => int.TryParse(x, out var n) ? n : throw new HataliIstekHatasi($"Geçersiz soru numarası: {x}")).ToList()
        }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Değerlendirmeniz kaydedildi.");
        return Redirect(Url.Action(nameof(Rapor), new { id }) + "#improvements");
    }

    /// <summary>§10 Sınavın genel değerlendirmesi.</summary>
    [HttpPost]
    public async Task<IActionResult> GenelDegerlendirme(Guid id, string? metin, CancellationToken ct)
    {
        await raporlar.GenelDegerlendirmeKaydetAsync(id, metin, ct);
        TempData.Bildirim(BildirimCesiti.Basari, string.IsNullOrWhiteSpace(metin) ? "Genel değerlendirme kaldırıldı." : "Genel değerlendirme kaydedildi.");
        return Redirect(Url.Action(nameof(Rapor), new { id }) + "#general-evaluation");
    }

    [HttpPost]
    public async Task<IActionResult> Analiz(Guid id, CancellationToken ct)
    {
        await raporlar.AnalizUretAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Yapay zeka yorumu oluşturuldu.");
        return Redirect(Url.Action(nameof(Rapor), new { id }) + "#analysis");
    }

    /// <summary>Sınav Başarısı Analiz ve Değerlendirme Formu (Excel).</summary>
    /// <param name="kimlikli">5.3 Toplu raporda öğrenci kimliği gizlidir; kimlikli liste açıkça istenir ve kayda geçer.</param>
    public async Task<IActionResult> RaporExcel(Guid id, bool kimlikli, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(id, ct);
        var baytlar = excel.SinavAnalizi(formlar.UstBilgi() with { Rapor = await UstBilgi(id, ct) }, rapor, await raporlar.PuanSayfasiKurAsync(id, !kimlikli, ct));
        if (kimlikli)
            await HttpContext.RequestServices.GetRequiredService<Sds.Application.Audit.DisaaktarmaDenetimi>()
                .KimlikliAsync("Exam", id, "sınav analiz formu (Excel)", ct);
        return File(baytlar, ExcelFormlari.IcerikTuru, ExcelFormlari.DosyaAdi($"{rapor.Sinav.DersKodu}-{rapor.Sinav.Ad}-analiz.xlsx"));
    }

    /// <summary>7.1 Word raporu.</summary>
    public async Task<IActionResult> RaporWord(Guid id, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(id, ct);
        var baytlar = HttpContext.RequestServices.GetRequiredService<IWordRaporCizicisi>().SinavRaporu(rapor, await iyilestirmeler.ListeleAsync(id, ct),
            await UstBilgi(id, ct));
        return File(baytlar, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", ExcelFormlari.DosyaAdi($"{rapor.Sinav.DersKodu}-{rapor.Sinav.Ad}-rapor.docx"));
    }

    public async Task<IActionResult> RaporPdf(Guid id, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(id, ct);
        var dosyaAdi = $"{rapor.Sinav.DersKodu}-{rapor.Sinav.Ad}-rapor.pdf";
        return File(pdf.Ciz(rapor, await UstBilgi(id, ct)), "application/pdf", string.Join("_", dosyaAdi.Split(Path.GetInvalidFileNameChars())));
    }

    /// <summary>6.2 Öğrenci performansı raporu (PDF, Excel, Word). Toplu rapor kimliksizdir; kimlikli indirme kayda geçer.</summary>
    public async Task<IActionResult> OgrenciDosyasi(Guid id, string bicim, bool kimlikli, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(id, ct);
        var analiz = await raporlar.OgrenciAnaliziKurAsync(id, !kimlikli, ct);
        var dosya = BelgeDosyasi(RaporBelgeleri.OgrenciBasarimi(await UstBilgi(id, ct), rapor.Sinav, analiz), bicim);
        if (kimlikli)
            await HttpContext.RequestServices.GetRequiredService<Sds.Application.Audit.DisaaktarmaDenetimi>()
                .KimlikliAsync("Exam", id, $"öğrenci performansı raporu ({bicim})", ct);
        return dosya;
    }

    /// <summary>6.2 İyileştirme raporu (PDF, Excel, Word): öneriler, dayanakları ve kararlar.</summary>
    public async Task<IActionResult> IyilestirmeDosyasi(Guid id, string bicim, CancellationToken ct)
    {
        var rapor = await raporlar.KurAsync(id, ct);
        return BelgeDosyasi(RaporBelgeleri.Iyilestirmeler(await UstBilgi(id, ct), rapor.Sinav, await iyilestirmeler.ListeleAsync(id, ct)), bicim);
    }

    private Task<RaporUstBilgiDto> UstBilgi(Guid sinavId, CancellationToken ct) =>
        HttpContext.RequestServices.GetRequiredService<RaporUstBilgiServisi>().SinavAsync(sinavId, ct);

    private FileContentResult BelgeDosyasi(RaporBelgesi belge, string bicim)
    {
        var (baytlar, tur, ad) = RaporDosyasi.Ciz(HttpContext.RequestServices.GetRequiredService<IRaporBelgeCizicisi>(), belge, bicim);
        return File(baytlar, tur, ad);
    }

    // ---------- Yardımcılar ----------

    private async Task<SinavFormGorunumModeli> FormAsync(SinavDto? sinav, SinavIstegi? gonderilen, Guid? dersId, CancellationToken ct)
    {
        var tum = await dersler.ListeleAsync(ct);
        var yonetilebilir = await kapsam.YonetilebilirDersIdlerAsync(tum.Select(c => c.Id).ToList(), ct);
        return new SinavFormGorunumModeli(sinav, await sablonlar.ListeleAsync(ct),
            tum.Where(c => yonetilebilir.Contains(c.Id)).OrderBy(c => c.Kod).ToList(), gonderilen, dersId);
    }

    private IActionResult BildirimHatalari(Guid id)
    {
        TempData.BildirimAlanlari(ModelState.Where(kv => kv.Value!.Errors.Count > 0).Select(kv => kv.Key));
        TempData.Bildirim(BildirimCesiti.Hata, string.Join("\n", ModelState
            .Where(kv => kv.Value!.Errors.Count > 0)
            .Select(kv => $"{AlanEtiketi(kv.Key)}: {kv.Value!.Errors[0].ErrorMessage}")));
        return RedirectToAction(nameof(Ayrinti), new { id });
    }

    private static string AlanEtiketi(string anahtar) => anahtar switch
    {
        nameof(SinavIstegi.Ad) => "Sınav adı",
        nameof(SinavIstegi.SinavTarihi) => "Tarih",
        nameof(SinavIstegi.SoruSayisi) => "Soru sayısı",
        nameof(SinavIstegi.EnFazlaPuan) => "Toplam puan",
        nameof(SinavIstegi.KitapcikSayisi) => "Kitapçık sayısı",
        _ => anahtar
    };
}
