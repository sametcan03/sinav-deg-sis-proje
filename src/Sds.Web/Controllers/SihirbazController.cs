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

namespace Sds.Web.Controllers;

/// <summary>
/// Sınav girişi sihirbazı (ders sayfasındaki "Yeni Sınav Girişi" / "Sınavı Düzenle").
/// Çoktan seçmeli: Dosya Yükleme → Cevap Anahtarı → Veri Eşleştirme → Not Düzenleme → Öğrenme Çıktıları.
/// Açık uçlu: Sınıf Listesi → Soru Sayısı → Not Yükleme → Not Düzenleme → Öğrenme Çıktıları.
/// Her adım mevcut servisleri kullanır; yetki ve kurallar servis katmanındadır.
/// </summary>
public class SihirbazController(
    SinavServisi sinavlar,
    DersServisi dersler,
    OptikSablonServisi sablonlar,
    CevapAnahtarServisi cevapAnahtarlari,
    OptikIceAktarmaServisi optik,
    SonucServisi sonuclar,
    SinifListesiServisi sinifListesi,
    DuzeltmeServisi duzeltmeler,
    AcikBitenPuanServisi acikBiten,
    CiktiEslestirmeServisi eslestirme,
    CiktiServisi ciktilar,
    SinavKagitServisi kagitlar,
    RaporServisi raporlar,
    DonemRaporServisi donemler,
    IExcelDisaAktarici excel) : Controller
{
    public static readonly string[] CoktanSecmeliAdimlari = ["Dosya Yükleme", "Cevap Anahtarı", "Veri Eşleştirme", "Not Düzenleme", "Öğrenme Çıktıları"];
    public static readonly string[] OeAdimlari = ["Sınıf Listesi", "Soru Sayısı", "Not Yükleme", "Not Düzenleme", "Öğrenme Çıktıları"];

    // ---------- Başlat ----------

    /// <summary>Ders sayfasındaki seçimle yeni sınav oluşturur ve sihirbazın ilk adımına gider.</summary>
    [HttpPost]
    public async Task<IActionResult> Baslat(Guid dersId, SinavTuru tur, SinavBicimi bicim, CancellationToken ct)
    {
        var mc = bicim is SinavBicimi.CokluSecim or SinavBicimi.Karma;
        Guid? sablonId = null;
        if (mc)
        {
            sablonId = (await sablonlar.ListeleAsync(ct)).FirstOrDefault(t => t.AktifMi)?.Id
                ?? throw new HataliIstekHatasi("Çoktan seçmeli sınav için önce yönetici bir optik şablon tanımlamalı.");
        }
        var ayniTur = (await sinavlar.ListeleAsync(dersId, ct)).Count(e => e.Tur == tur.ToString());
        var ad = Ui.SinavTuru(tur.ToString()) + (ayniTur > 0 ? $" {ayniTur + 1}" : "");

        var olusturulan = await sinavlar.OlusturAsync(new SinavOlusturmaIstegi
        {
            DersId = dersId,
            Ad = ad,
            SinavTarihi = DateOnly.FromDateTime(DateTime.Today),
            Tur = tur,
            Bicim = bicim,
            SoruSayisi = bicim == SinavBicimi.Karma ? 20 : mc ? 20 : 10,
            CokluSecimSayisi = bicim == SinavBicimi.Karma ? 15 : null,
            EnFazlaPuan = 100,
            KitapcikSayisi = 1,
            PuanlariDinamikDagit = true,
            OptikSablonId = sablonId
        }, ct);
        // Karma sınav sihirbaz yerine sınav sayfalarında yürür (optik + puan tablosu).
        if (bicim == SinavBicimi.Karma)
            return RedirectToAction("Ayrinti", "Sinavlar", new { id = olusturulan.Id });
        return RedirectToAction(nameof(Liste), new { id = olusturulan.Id, adim = 1 });
    }

    // ---------- Adımlar ----------

    public async Task<IActionResult> Liste(Guid id, int? adim, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        if (sinav.Bicim == nameof(SinavBicimi.Karma))
            return RedirectToAction("Ayrinti", "Sinavlar", new { id });
        var ders = await dersler.GetirAsync(sinav.DersId, ct);
        var mc = sinav.Bicim == nameof(SinavBicimi.CokluSecim);

        var kayitlar = mc ? await sonuclar.KayitlarListeleAsync(id, null, ct) : [];
        var liste = await sinifListesi.GetirAsync(id, ct);
        var sonucListelemesi = await sonuclar.ListeleAsync(id, ct);
        var anahtarlar = mc ? await cevapAnahtarlari.ListeleAsync(id, ct) : [];
        var harita = await eslestirme.GetirAsync(id, ct);
        var optikDosya = mc ? await optik.DosyaGetirAsync(id, ct) : null;

        var notlanan = sonucListelemesi.Any(r => r.HamPuan is not null);
        var eslenen = harita.OnayliSayi > 0 || sinav.Durum != nameof(SinavDurumu.Taslak);
        bool[] biten = mc
            ? [optikDosya is not null,
               anahtarlar.Count == sinav.KitapcikSayisi,
               kayitlar.Count > 0 && kayitlar.All(r => r.EslestirmeDurumu is not (nameof(EslestirmeDurumu.Eslesmeyen) or nameof(EslestirmeDurumu.OnerilenEslestirme))),
               notlanan,
               eslenen]
            : [liste.Ogrenciler.Count > 0,
               liste.Ogrenciler.Count > 0 || notlanan,
               notlanan,
               notlanan,
               eslenen];
        var basliklar = mc ? CoktanSecmeliAdimlari : OeAdimlari;
        var adimlar = basliklar.Select((t, i) => new SihirbazAdimi(i + 1, t, biten[i])).ToList();
        // Adım verilmezse ilk tamamlanmamış adım açılır.
        var guncel = Math.Clamp(adim ?? (adimlar.FirstOrDefault(s => !s.Biten)?.Numara ?? 5), 1, 5);

        var model = new SihirbazGorunumModeli
        {
            Sinav = sinav,
            Ders = ders,
            Adim = guncel,
            Adimlar = adimlar,
            SinifListesi = liste,
            OptikDosya = optikDosya,
            Kayitlar = kayitlar,
            Sonuclar = sonucListelemesi
        };

        switch (guncel)
        {
            case 1 when mc:
            case 3 when mc:
                model = Ile(model, sablon: sinav.OptikSablonId is { } t ? await sablonlar.GetirAsync(t, ct) : null);
                break;
            case 2 when mc:
                var secenekSayisi = sinav.OptikSablonId is { } tid ? (await sablonlar.GetirAsync(tid, ct)).SecenekSayisi : 5;
                var kitapciklar = Enumerable.Range(0, sinav.KitapcikSayisi).Select(i => ((char)('A' + i)).ToString()).ToList();
                model = Ile(model, anahtarlar: new CevapAnahtarSayfaGorunumModeli(sinav, kitapciklar, anahtarlar.ToDictionary(k => k.Kitapcik), secenekSayisi, kayitlar));
                break;
            case 2:
            case 3 when !mc:
                model = Ile(model, kagit: await DeneKagidiAsync(id, ct));
                break;
            case 4:
                var rapor = await raporlar.KurAsync(id, ct);
                Dictionary<Guid, string> harfler = [];
                if (sinav.Tur is nameof(SinavTuru.Final) or nameof(SinavTuru.Butunleme))
                    harfler = (await donemler.KurAsync(sinav.DersId, ct)).Ogrenciler.ToDictionary(s => s.OgrenciId, s => s.Harf);
                model = Ile(model, ozet: rapor.Ozet, duzeltmeler: await duzeltmeler.ListeleAsync(id, ct), harfler: harfler);
                break;
            case 5:
                var secenekSayi5 = mc && sinav.OptikSablonId is { } t5 ? (await sablonlar.GetirAsync(t5, ct)).SecenekSayisi : 5;
                var kitapciklar5 = Enumerable.Range(0, sinav.KitapcikSayisi).Select(i => ((char)('A' + i)).ToString()).ToList();
                model = Ile(model,
                    anahtarlar: mc ? new CevapAnahtarSayfaGorunumModeli(sinav, kitapciklar5, anahtarlar.ToDictionary(k => k.Kitapcik), secenekSayi5, kayitlar) : null,
                    eslestirme: harita, ciktilar: await ciktilar.ListeleAsync(sinav.DersId, ct), kagit: await DeneKagidiAsync(id, ct));
                break;
        }

        ViewData["ReturnUrl"] = model.Url(guncel);
        return View(model);
    }

    // ---------- 1. adım: dosyalar ----------

    [HttpPost]
    [RequestSizeLimit(OptikIceAktarmaServisi.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<IActionResult> OptikYukle(Guid id, IFormFile? dosya, CancellationToken ct)
    {
        if (dosya is null || dosya.Length == 0)
            throw new HataliIstekHatasi("Bir optik okuyucu dosyası seçin.");
        var veri = await OkuAsync(dosya, ct);
        var sinav = await sinavlar.GetirAsync(id, ct);

        // Henüz cevap anahtarı girilmediyse soru ve kitapçık sayısı dosyadan alınır.
        if (sinav.OptikSablonId is { } sablonId && (await cevapAnahtarlari.ListeleAsync(id, ct)).Count == 0)
        {
            var (sorular, kitapciklar) = await optik.InceleAsync(sablonId, veri, ct);
            var sayi = sorular ?? sinav.SoruSayisi;
            if (sayi != sinav.SoruSayisi || kitapciklar != sinav.KitapcikSayisi)
                await sinavlar.GuncelleAsync(id, IstegeDonustur(sinav, soruSayisi: sayi, kitapcikSayisi: kitapciklar), ct);
        }

        var sonuc = await optik.IceAktarAsync(id, dosya.FileName, dosya.ContentType, veri, ct);
        sinav = await sinavlar.GetirAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari,
            $"Optik dosya eklendi: {sonuc.SatirSayisi} satır, {sinav.SoruSayisi} soru, {sinav.KitapcikSayisi} kitapçık." +
            (sonuc.EslesmeyenSayi + sonuc.OnerilenSayi > 0 ? $" {sonuc.EslesmeyenSayi + sonuc.OnerilenSayi} satır eşleştirme bekliyor." : ""));
        return Adim(id, 1);
    }

    [HttpPost]
    public async Task<IActionResult> OptikKaldir(Guid id, CancellationToken ct)
    {
        await optik.KaldirAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Optik dosya kaldırıldı.");
        return Adim(id, 1);
    }

    [HttpPost]
    [RequestSizeLimit(SayfaTablosu.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<IActionResult> SinifListesiYukle(Guid id, IFormFile? dosya, int adim, CancellationToken ct)
    {
        if (dosya is null || dosya.Length == 0)
            throw new HataliIstekHatasi("Bir sınıf listesi dosyası (.xlsx) seçin.");
        var listeleme = await sinifListesi.DosyaYukleAsync(id, dosya.FileName, dosya.ContentType, await OkuAsync(dosya, ct), ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Sınıf listesi eklendi: {listeleme.EklenenSayi} öğrenci." +
            (listeleme.Uyarilar.Count > 0 ? "\n" + string.Join("\n", listeleme.Uyarilar.Take(5)) : ""));
        return Adim(id, adim);
    }

    [HttpPost]
    public async Task<IActionResult> SinifListesiTemizle(Guid id, int adim, CancellationToken ct)
    {
        await sinifListesi.TemizleAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Sınıf listesi kaldırıldı.");
        return Adim(id, adim);
    }

    // ---------- Ayarlar (çoktan seçmelide 2., açık uçluda 2. adım) ----------

    [HttpPost]
    public async Task<IActionResult> Ayarlar(Guid id, int soruSayisi, decimal enFazlaPuan, int? kitapcikSayisi, CancellationToken ct)
    {
        if (soruSayisi is < 1 or > 200)
            throw new HataliIstekHatasi("Soru sayısı 1 ile 200 arasında olmalı.", "questionCount");
        if (enFazlaPuan is <= 0 or > 1000)
            throw new HataliIstekHatasi("Maksimum puan 0 ile 1000 arasında olmalı.", "maxScore");
        var sinav = await sinavlar.GetirAsync(id, ct);
        await sinavlar.GuncelleAsync(id, IstegeDonustur(sinav, soruSayisi, enFazlaPuan, kitapcikSayisi ?? sinav.KitapcikSayisi), ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{soruSayisi} soru, maksimum {Ui.N(enFazlaPuan)} puan olarak tanımlandı.");
        return Adim(id, 2);
    }

    // ---------- 3. adım: veri eşleştirme ----------

    [HttpPost]
    public async Task<IActionResult> Eslestir(Guid id, Guid kayitId, string? ogrenciNo, string? tamAd, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ogrenciNo))
            throw new HataliIstekHatasi("Eşleştirmek için hem optik satırı hem de sınıf listesinden öğrenciyi seçin.");
        var kayit = await sonuclar.KayitEslestirAsync(id, kayitId,
            new OptikKayitEslestirmeIstegi { OgrenciNo = ogrenciNo.Trim(), TamAd = tamAd }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Satır {kayit.SatirNumarasi}, {kayit.OgrenciNo} {kayit.OgrenciAdi} ile eşleştirildi.");
        return Adim(id, 3);
    }

    [HttpPost]
    public async Task<IActionResult> Yoksay(Guid id, Guid kayitId, CancellationToken ct)
    {
        var kayit = await sonuclar.KayitEslestirAsync(id, kayitId, new OptikKayitEslestirmeIstegi { Yoksayma = true }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Satır {kayit.SatirNumarasi} puanlamadan çıkarıldı.");
        return Adim(id, 3);
    }

    [HttpPost]
    public async Task<IActionResult> EslestirmeyiSifirla(Guid id, Guid kayitId, CancellationToken ct)
    {
        var kayit = await sonuclar.KayitSifirlaAsync(id, kayitId, ct);
        TempData.Bildirim(BildirimCesiti.Basari, kayit.ElleMi
            ? $"{kayit.HamOgrenciNo} için ekrandan girilen cevaplar silindi."
            : $"Satır {kayit.SatirNumarasi} için eşleştirme geri alındı.");
        return Adim(id, 3);
    }

    /// <summary>Optikte okunmayan öğrencinin cevapları ekrandan girilir.</summary>
    [HttpPost]
    public async Task<IActionResult> ElleCevaplar(Guid id, ElleCevapIstegi istek, CancellationToken ct)
    {
        var kayit = await sonuclar.ElleKayitEkleAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{kayit.OgrenciNo} {kayit.OgrenciAdi} için cevaplar girildi ve puanlandı.");
        return Adim(id, 3);
    }

    // ---------- 4. adım: not düzenleme ----------

    [HttpPost]
    public async Task<IActionResult> Bonus(Guid id, decimal miktar, string? gerekce, List<Guid>? ogrenciIdler, CancellationToken ct)
    {
        var sonuc = await duzeltmeler.BonusEkleAsync(id, new BonusIstegi { Miktar = miktar, Gerekce = gerekce, OgrenciIdler = ogrenciIdler }, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{sonuc.EtkilenenSayi} öğrenciye {Ui.N(miktar)} puan eklendi."
            + (sonuc.Uyarilar.Count > 0 ? " " + string.Join(" ", sonuc.Uyarilar) : ""));
        return Adim(id, 4);
    }

    [HttpPost]
    [RequestSizeLimit(SayfaTablosu.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<IActionResult> ProjePuanlari(Guid id, IFormFile? dosya, CancellationToken ct)
    {
        if (dosya is null || dosya.Length == 0)
            throw new HataliIstekHatasi("Proje notları dosyası (.xlsx) seçin.");
        var sonuc = await duzeltmeler.ProjePuanlariIceAktarAsync(id, dosya.FileName, await OkuAsync(dosya, ct), ct);
        TempData.Bildirim(sonuc.Uyarilar.Count == 0 ? BildirimCesiti.Basari : BildirimCesiti.Bilgi,
            $"{sonuc.EtkilenenSayi} öğrencinin proje puanı eklendi." +
            (sonuc.Uyarilar.Count > 0 ? "\n" + string.Join("\n", sonuc.Uyarilar.Take(8)) : ""));
        return Adim(id, 4);
    }

    [HttpPost]
    public async Task<IActionResult> DuzeltmeleriTemizle(Guid id, string? gerekce, CancellationToken ct)
    {
        await duzeltmeler.TemizleAsync(id, null, ct, gerekce);
        TempData.Bildirim(BildirimCesiti.Basari, "Tüm ek puanlar kaldırıldı.");
        return Adim(id, 4);
    }

    /// <summary>Açık uçlu sınavda tablodan değiştirilen ham puanlar (boş: sınava girmedi).</summary>
    [HttpPost]
    public async Task<IActionResult> PuanlariKaydet(Guid id, Dictionary<Guid, string>? puanlar, string? gerekce, CancellationToken ct)
    {
        var guncel = (await sonuclar.ListeleAsync(id, ct)).ToDictionary(r => r.OgrenciId);
        var degisen = 0;
        foreach (var (ogrenciId, metin) in puanlar ?? [])
        {
            if (!SayfaTablosu.DeneAyristirPuan(metin ?? "", out var value))
                throw new HataliIstekHatasi($"Geçersiz not: {metin}", $"scores[{ogrenciId}]");
            if (guncel.TryGetValue(ogrenciId, out var r) && r.HamPuan == value)
                continue;
            await acikBiten.PuanAyarlaAsync(id, ogrenciId, new AcikBitenPuanIstegi { HamPuan = value, Gerekce = gerekce }, ct);
            degisen++;
        }
        TempData.Bildirim(BildirimCesiti.Basari, degisen == 0 ? "Değişiklik yok." : $"{degisen} öğrencinin notu kaydedildi.");
        return Adim(id, 4);
    }

    public async Task<IActionResult> PuanlariDisaAktar(Guid id, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        var baytlar = excel.SinavPuanlari(sinav, await sonuclar.ListeleAsync(id, ct));
        return File(baytlar, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            DosyaAdi($"{sinav.DersKodu}-{sinav.Ad}-notlar.xlsx"));
    }

    // ---------- Açık uçlu 3. adım: not yükleme ----------

    [HttpPost]
    [RequestSizeLimit(SayfaTablosu.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<IActionResult> PuanlariYukle(Guid id, IFormFile? dosya, string? gerekce, CancellationToken ct)
    {
        if (dosya is null || dosya.Length == 0)
            throw new HataliIstekHatasi("Not dosyası (.xlsx) seçin.");
        var sonuc = await acikBiten.IceAktarAsync(id, dosya.FileName, dosya.ContentType, await OkuAsync(dosya, ct), gerekce, ct);
        TempData.Bildirim(sonuc.Uyarilar.Count == 0 ? BildirimCesiti.Basari : BildirimCesiti.Bilgi,
            $"{sonuc.NotlananSayi} öğrencinin notu yüklendi, {sonuc.DevamsizSayi} öğrenci girmedi." +
            (sonuc.Uyarilar.Count > 0 ? "\n" + string.Join("\n", sonuc.Uyarilar.Take(8)) : ""));
        return Adim(id, 4);
    }

    // ---------- 5. adım: öğrenme çıktıları ----------

    /// <summary>B, C... kitapçıklarının her sırasındaki sorunun A'daki numarası.</summary>
    [HttpPost]
    public async Task<IActionResult> SiraKaydet(Guid id, string kitapcik, List<int> sira, List<string?>? secenek, CancellationToken ct)
    {
        var anahtar = (await cevapAnahtarlari.ListeleAsync(id, ct)).FirstOrDefault(k => k.Kitapcik == kitapcik)
            ?? throw new HataliIstekHatasi($"Önce {kitapcik} kitapçığının cevap anahtarını girin.");
        // Anahtar, kitapçıktaki sıraya göredir (öğrencinin gördüğü 1., 2., ... soru); şıklar yerinde kalır,
        // yalnızca her sıranın A kitapçığındaki karşılığı değişir.
        if (sira.Count != anahtar.Cevaplar.Count || sira.Distinct().Count() != sira.Count || sira.Any(q => q < 1 || q > anahtar.Cevaplar.Count))
            throw new HataliIstekHatasi("Her hücreye farklı bir soru numarası girilmeli (tüm hücreleri doldurun).");
        await cevapAnahtarlari.AyarlaAsync(id, kitapcik, new CevapAnahtarIstegi
        {
            Cevaplar = anahtar.Cevaplar, SoruSirasi = sira, SecenekSiralari = (secenek ?? []).Select(s => s ?? "").ToList()
        }, ct);
        var sikli = (secenek ?? []).Any(s => !string.IsNullOrWhiteSpace(s));
        TempData.Bildirim(BildirimCesiti.Basari, $"{kitapcik} kitapçığının soru{(sikli ? " ve şık" : "")} eşleştirmesi kaydedildi; sonuçlar yeniden hesaplandı.");
        return Adim(id, 5);
    }

    /// <summary>Öğrenme çıktısı × soru tablosu. finish=true: sınav tamamlanır ve analiz açılır.</summary>
    [HttpPost]
    public async Task<IActionResult> MatrisKaydet(Guid id, List<string>? baglantilar, bool bitirme, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        var matris = Enumerable.Range(1, sinav.SoruSayisi).ToDictionary(n => n, _ => new List<Guid>());
        foreach (var baglanti in baglantilar ?? [])
            if (baglanti.Split(':') is [var q, var o] && int.TryParse(q, out var n) && Guid.TryParse(o, out var ciktiId) && matris.ContainsKey(n))
                matris[n].Add(ciktiId);
        await eslestirme.MatrisAyarlaAsync(id, matris, ct);

        if (!bitirme)
        {
            TempData.Bildirim(BildirimCesiti.Basari, "Öğrenme çıktısı eşleştirmeleri kaydedildi.");
            return Adim(id, 5);
        }
        if (matris.Values.All(v => v.Count == 0))
            throw new HataliIstekHatasi("Analiz için en az bir soruyu bir öğrenme çıktısıyla ilişkilendirin.");
        if (sinav.Durum == nameof(SinavDurumu.Taslak))
            await sinavlar.TamamlaAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Sınav kaydedildi.");
        return RedirectToAction("Rapor", "Sinavlar", new { id });
    }

    // ---------- Sıfırla ----------

    /// <summary>Adımın verisini temizler (onaylı).</summary>
    [HttpPost]
    public async Task<IActionResult> Sifirla(Guid id, int adim, string? gerekce, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(id, ct);
        var mc = sinav.Bicim == nameof(SinavBicimi.CokluSecim);
        switch (mc ? adim : adim + 10)
        {
            case 1:
                if (await optik.DosyaGetirAsync(id, ct) is not null) await optik.KaldirAsync(id, ct);
                if ((await sinifListesi.GetirAsync(id, ct)).Ogrenciler.Count > 0) await sinifListesi.TemizleAsync(id, ct);
                break;
            case 2:
                foreach (var anahtar in await cevapAnahtarlari.ListeleAsync(id, ct))
                    await cevapAnahtarlari.SilAsync(id, anahtar.Kitapcik, ct);
                break;
            case 3:
                foreach (var r in (await sonuclar.KayitlarListeleAsync(id, null, ct))
                         .Where(r => !r.ElleMi && r.EslestirmeDurumu is nameof(EslestirmeDurumu.ElleEslesen) or nameof(EslestirmeDurumu.Yoksayilan)))
                    await sonuclar.KayitSifirlaAsync(id, r.Id, ct);
                break;
            case 4:
            case 14:
                await duzeltmeler.TemizleAsync(id, null, ct, gerekce);
                break;
            case 5:
            case 15:
                await eslestirme.TemizleAsync(id, ct);
                break;
            case 11:
                await sinifListesi.TemizleAsync(id, ct);
                break;
            case 12:
                await sinavlar.GuncelleAsync(id, IstegeDonustur(sinav, soruSayisi: 10, enFazlaPuan: 100), ct);
                break;
            case 13:
                foreach (var r in (await sonuclar.ListeleAsync(id, ct)).Where(r => r.HamPuan is not null))
                    await acikBiten.PuanAyarlaAsync(id, r.OgrenciId, new AcikBitenPuanIstegi { Gerekce = "Sihirbazda adım sıfırlandı" }, ct);
                break;
        }
        TempData.Bildirim(BildirimCesiti.Basari, "Adım sıfırlandı.");
        return Adim(id, adim);
    }

    // ---------- Yardımcılar ----------

    private RedirectToActionResult Adim(Guid id, int adim) => RedirectToAction(nameof(Liste), new { id, adim });

    private async Task<SinavKagitDto?> DeneKagidiAsync(Guid id, CancellationToken ct)
    {
        try
        {
            return await kagitlar.GetirAsync(id, ct);
        }
        catch (BulunamadiHatasi)
        {
            return null;
        }
    }

    private static SinavIstegi IstegeDonustur(SinavDto e, int? soruSayisi = null, decimal? enFazlaPuan = null, int? kitapcikSayisi = null) => new()
    {
        Ad = e.Ad,
        SinavTarihi = e.SinavTarihi,
        Tur = Enum.Parse<SinavTuru>(e.Tur),
        Bicim = Enum.Parse<SinavBicimi>(e.Bicim),
        SoruSayisi = soruSayisi ?? e.SoruSayisi,
        CokluSecimSayisi = e.CokluSecimSayisi,
        EnFazlaPuan = enFazlaPuan ?? e.EnFazlaPuan,
        KitapcikSayisi = e.Bicim == nameof(SinavBicimi.AcikBiten) ? 1 : Math.Clamp(kitapcikSayisi ?? e.KitapcikSayisi, 1, 6),
        PuanlariDinamikDagit = true,
        CokluDogruIzinVermeSecenekleri = false,
        OptikSablonId = e.OptikSablonId
    };

    private static SihirbazGorunumModeli Ile(SihirbazGorunumModeli m,
        OptikSablonDto? sablon = null, CevapAnahtarSayfaGorunumModeli? anahtarlar = null, PuanOzetDto? ozet = null,
        List<PuanDuzeltmeDto>? duzeltmeler = null, Dictionary<Guid, string>? harfler = null,
        SinavEslestirmeDto? eslestirme = null, List<OgrenmeCiktiDto>? ciktilar = null, SinavKagitDto? kagit = null) => new()
    {
        Sinav = m.Sinav, Ders = m.Ders, Adim = m.Adim, Adimlar = m.Adimlar,
        SinifListesi = m.SinifListesi, OptikDosya = m.OptikDosya, Kayitlar = m.Kayitlar, Sonuclar = m.Sonuclar,
        Sablon = sablon ?? m.Sablon, Anahtarlar = anahtarlar ?? m.Anahtarlar, Ozet = ozet ?? m.Ozet,
        Duzeltmeler = duzeltmeler ?? m.Duzeltmeler, DonemHarfleri = harfler ?? m.DonemHarfleri,
        Eslestirme = eslestirme ?? m.Eslestirme, Ciktilar = ciktilar ?? m.Ciktilar, Kagit = kagit ?? m.Kagit
    };

    private static async Task<byte[]> OkuAsync(IFormFile dosya, CancellationToken ct)
    {
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        return tampon.ToArray();
    }

    private static string DosyaAdi(string ad) => string.Join("_", ad.Split(Path.GetInvalidFileNameChars()));
}
