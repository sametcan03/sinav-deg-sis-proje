using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 4.3 "Yapay zekâya gönderilen veriler kimliksizleştirilir, onaysız kişisel veri aktarılmaz; kullanılan model ve
/// sürümü kaydedilir; yapay zekâ notları kendiliğinden değiştirmez."
/// </summary>
public class AiGecitTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Sinav _sinav;
    private readonly Ogrenci _ogrenci;

    /// <summary>PDF'ten çıkarılan metni test belirler (boş = taranmış PDF).</summary>
    private class SabitCikarici(string metin) : IBelgeMetinCikaricisi
    {
        public CikarilanBelge Cikar(string dosyaAdi, byte[] veri) =>
            dosyaAdi.EndsWith(".pdf") ? new(metin, "application/pdf") : new(System.Text.Encoding.UTF8.GetString(veri), "text/plain");
    }

    public AiGecitTestleri()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _sinav = new Sinav
        {
            DersId = ders.Id, Ad = "Vize", Bicim = SinavBicimi.CokluSecim, SoruSayisi = 2, EnFazlaPuan = 100,
            KitapcikSayisi = 1, SkorlarDagitmaDinamik = true
        };
        _kurum.Db.Sinavlar.Add(_sinav);
        for (var n = 1; n <= 2; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnFazlaSkorlar = 50 });
        _kurum.Db.OgrenmeCiktilari.Add(new OgrenmeCiktisi { DersId = ders.Id, Numara = 1, Aciklama = "Bir" });
        _ogrenci = new Ogrenci { OgrenciNo = "203301099", TamAd = "Zeynep Kara" };
        _kurum.Db.Ogrenciler.Add(_ogrenci);
        _kurum.Db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = _sinav.Id, OgrenciId = _ogrenci.Id });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private SinavKagitServisi Kagitlar(string pdfMetni = "") => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new SabitCikarici(pdfMetni));
    private CevapAnahtarServisi Anahtarlar => new(_kurum.Db, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), _kurum.Guncel);
    private CevapAnahtarAyristirmaServisi Ayristirici(KaydedenAi ai, string pdfMetni = "") => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Kagitlar(pdfMetni), ai, Anahtarlar);
    private CiktiEslestirmeServisi Eslestirme(KaydedenAi ai, string pdfMetni = "") => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Kagitlar(pdfMetni), ai);

    private static readonly string AnahtarJson = JsonSerializer.Serialize(new
    {
        questions = new[] { 1, 2 }.Select(n => new { number = n, text = $"Soru {n}", options = new[] { "a", "b", "c", "d", "e" }, answer = "A", points = 0 })
    });

    private static readonly string HaritaJson = JsonSerializer.Serialize(new
    {
        questions = new[] { 1, 2 }.Select(n => new
            { number = n, text = $"Soru {n}", topic = "", outcomes = new[] { new { code = "ÖÇ1", confidence = 0.9, rationale = "r", role = "primary" } } })
    });

    private List<DenetimGunlugu> AiKayitlari() => _kurum.Db.DenetimKayitlari.AsNoTracking().Where(a => a.Islem == AiGecidi.DenetimIslemi).OrderBy(a => a.Id).ToList();

    [Fact]
    public async Task Temizle_pdf_mi_gonderilen_olarak_belge_ve_the_cagir_mi_kaydedilen()
    {
        await Kagitlar("1. Olasılık nedir? 2. Bayes kuralı").DosyaYukleAsync(_sinav.Id, "vize.pdf", [1, 2, 3], default);
        var ai = new KaydedenAi(AnahtarJson) { Pdf = true };

        await Ayristirici(ai, "1. Olasılık nedir? 2. Bayes kuralı").AyristirAsync(_sinav.Id, default);

        Assert.Single(ai.Istekler.Single().Belgeler);
        var gunluk = AiKayitlari().Single();
        Assert.Equal(_kurum.CsOgretmeni.Id, gunluk.KullaniciId);
        Assert.Equal(_sinav.Id.ToString(), gunluk.VarlikId);
        var degerler = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(gunluk.YeniDegerler!)!;
        Assert.Equal(AiOzellikleri.CevapAnahtarAyristirmasi, degerler["Ozellik"].GetString());
        Assert.Equal("Fake", degerler["Saglayici"].GetString());
        Assert.Equal("fake-1", degerler["Model"].GetString());
        Assert.Equal(0, degerler["KimliksizlestirilenAlan"].GetInt32());
        Assert.Contains("PDF", degerler["Gonderim"].GetString());
        Assert.Contains("fake-1", gunluk.Ozet);
    }

    [Fact]
    public async Task Pdf_ile_kisisel_veri_mi_degistirilen_ile_karartilmis_metin()
    {
        const string metin = "Ad Soyad: Zeynep Kara  No: 203301099\n1. Olasılık nedir? 2. Bayes kuralı";
        await Kagitlar(metin).DosyaYukleAsync(_sinav.Id, "kagit.pdf", [1, 2, 3], default);
        var ai = new KaydedenAi(HaritaJson) { Pdf = true };

        await Eslestirme(ai, metin).OnerAsync(_sinav.Id, new EslestirmeOnermeIstegi(), default);

        var gonderilen = ai.Istekler.Single();
        Assert.Empty(gonderilen.Belgeler); // ham PDF gitmedi
        Assert.Contains("Bayes kuralı", gonderilen.KullaniciIstemi);
        Assert.DoesNotContain("Zeynep", gonderilen.KullaniciIstemi);
        Assert.DoesNotContain("203301099", gonderilen.KullaniciIstemi);
        var gunluk = AiKayitlari().Single();
        Assert.Contains("kişisel veri bulundu", gunluk.Ozet);
        Assert.Contains("2 alan kimliksizleştirildi", gunluk.Ozet);
        Assert.Contains(AiOzellikleri.CiktiEslestirmesi, gunluk.Ozet);
    }

    [Fact]
    public async Task Taranmis_pdf_gerektirir_acik_onay()
    {
        await Kagitlar().DosyaYukleAsync(_sinav.Id, "tarama.pdf", [1, 2, 3], default);
        var ai = new KaydedenAi(AnahtarJson, HaritaJson) { Pdf = true };

        await Assert.ThrowsAsync<AiOnayGerekliHatasi>(() => Ayristirici(ai).AyristirAsync(_sinav.Id, default));
        await Assert.ThrowsAsync<AiOnayGerekliHatasi>(() => Eslestirme(ai).OnerAsync(_sinav.Id, new EslestirmeOnermeIstegi(), default));
        Assert.Empty(ai.Istekler); // onaysız hiçbir şey gitmedi
        Assert.Empty(AiKayitlari());

        await Ayristirici(ai).AyristirAsync(_sinav.Id, taranmisOnaylamaBelgesi: true, default);
        Assert.Single(ai.Istekler.Single().Belgeler);
        Assert.Contains("onayıyla", AiKayitlari().Single().Ozet);

        // PDF desteklemeyen sağlayıcıda taranmış dosya gönderilemez (onay olsa da).
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Ayristirici(new KaydedenAi(AnahtarJson)).AyristirAsync(_sinav.Id, true, default));
    }

    [Fact]
    public async Task Basarisiz_cagir_mi_kaydedilen_fazla()
    {
        await Kagitlar().MetinAyarlaAsync(_sinav.Id, new SinavKagitMetinIstegi { Metin = "1. Soru metni 2. Soru metni" }, default);
        var ai = new KaydedenAi("{}") { HatayaDusur = "Sağlayıcıya ulaşılamadı" };

        await Assert.ThrowsAsync<ServisUlasilamazHatasi>(() => Ayristirici(ai).AyristirAsync(_sinav.Id, default));

        var gunluk = AiKayitlari().Single();
        Assert.Contains("başarısız", gunluk.Ozet);
        Assert.Contains("Sağlayıcıya ulaşılamadı", gunluk.YeniDegerler);
    }

    [Fact]
    public async Task Ai_akislar_asla_degisiklik_sonuclar_veya_anahtarlar_olmadan_onay()
    {
        // Kesin anahtar ve puanlanmış sonuç.
        var anahtar = new CevapAnahtari { SinavId = _sinav.Id, Kitapcik = "A" };
        anahtar.Ogeler.Add(new CevapAnahtarOgesi { Konum = 1, DogruSecenekler = "B" });
        anahtar.Ogeler.Add(new CevapAnahtarOgesi { Konum = 2, DogruSecenekler = "C" });
        _kurum.Db.CevapAnahtarlari.Add(anahtar);
        var sorular = _kurum.Db.SinavSorulari.Where(q => q.SinavId == _sinav.Id).OrderBy(q => q.Numara).ToList();
        var sonuc = new SinavSonucu { SinavId = _sinav.Id, OgrenciId = _ogrenci.Id, Katilim = KatilimDurumu.Katildi, HamPuan = 50, FinalPuani = 50 };
        sonuc.Cevaplar.Add(new SinavCevabi { SinavSoruId = sorular[0].Id, Puan = 50, VerilenSecenek = "B" });
        sonuc.Cevaplar.Add(new SinavCevabi { SinavSoruId = sorular[1].Id, Puan = 0, VerilenSecenek = "A" });
        _kurum.Db.SinavSonuclari.Add(sonuc);
        await _kurum.Db.SaveChangesAsync();
        string Anlik() => JsonSerializer.Serialize(new
        {
            anahtarlar = _kurum.Db.CevapAnahtarlari.AsNoTracking().Include(k => k.Ogeler).Select(k => new { k.Kitapcik, ogeler = k.Ogeler.OrderBy(i => i.Konum).Select(i => i.DogruSecenekler).ToList() }).ToList(),
            sonuclar = _kurum.Db.SinavSonuclari.AsNoTracking().Include(r => r.Cevaplar).Select(r => new { r.HamPuan, r.FinalPuani, cevaplar = r.Cevaplar.OrderBy(a => a.Puan).Select(a => new { a.Puan, a.VerilenSecenek }).ToList() }).ToList(),
            skorlar = _kurum.Db.SinavSorulari.AsNoTracking().Where(q => q.SinavId == _sinav.Id).OrderBy(q => q.Numara).Select(q => q.EnFazlaSkorlar).ToList()
        });
        var once = Anlik();

        await Kagitlar().MetinAyarlaAsync(_sinav.Id, new SinavKagitMetinIstegi { Metin = "1. Soru metni 2. Soru metni" }, default);
        // Yapay zekâ farklı bir anahtar "buluyor": A, A.
        var taslak = await Ayristirici(new KaydedenAi(AnahtarJson)).AyristirAsync(_sinav.Id, default);
        var eslestirme = await Eslestirme(new KaydedenAi(HaritaJson)).OnerAsync(_sinav.Id, new EslestirmeOnermeIstegi(), default);
        var analiz = JsonSerializer.Serialize(new
        {
            summary = "Özet", findings = Array.Empty<object>(), recommendations = new[] { "Tekrar" },
            suggestions = new[] { new { action = "ÖÇ1 tekrar edilmeli", rationale = "düşük", outcomeCode = "ÖÇ1", questionNumbers = new[] { 2 }, citedRate = 0m } }
        });
        await new RaporServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi(analiz), _kurum.Kurallar)
            .AnalizUretAsync(_sinav.Id, default);

        Assert.Equal(once, Anlik()); // anahtar, puanlar, sonuçlar aynı
        Assert.Equal("Taslak", taslak.Durum);
        Assert.All(eslestirme.Sorular.SelectMany(q => q.Ciktilar), l => Assert.Equal(nameof(BaglantiDurumu.Onerilen), l.Durum));
        Assert.All(_kurum.Db.IyilestirmeIslemleri.AsNoTracking(), a => Assert.Equal("Proposed", a.Durum));
        Assert.Equal(3, AiKayitlari().Count); // her çağrı kayıtlı
    }
}
