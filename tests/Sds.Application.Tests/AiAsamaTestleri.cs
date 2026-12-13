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

/// <summary>İstekleri kaydeden sahte yapay zekâ: sırayla verilen yanıtları döner.</summary>
public class KaydedenAi(params string[] cevaplar) : IAiIstemcisi
{
    private int _sonraki;
    public List<AiIstegi> Istekler { get; } = [];
    public bool YapilandirildiMi => true;
    public string SaglayiciAdi => "Fake";
    public bool Pdf { get; init; }
    public bool DesteklermePdf => Pdf;
    /// <summary>Doluysa çağrı bu iletiyle başarısız olur (sağlayıcıya ulaşılamadı).</summary>
    public string? HatayaDusur { get; init; }

    public Task<AiYaniti> TamamlaAsync(AiIstegi istek, CancellationToken ct)
    {
        Istekler.Add(istek);
        if (HatayaDusur is not null)
            throw new AiUlasilamazHatasi(HatayaDusur);
        return Task.FromResult(new AiYaniti(cevaplar[Math.Min(_sonraki++, cevaplar.Length - 1)], "fake-1"));
    }
}

/// <summary>
/// Aşama 4: 4.1 cevap anahtarı ayrıştırma ve düzeltme (kabul 5), 4.2 çok çıktılı soruda puan payı ve çift sayım
/// olmaması (kabul 6), 4.3 yapay zekâya kişisel veri gitmemesi.
/// </summary>
public class AiAsamaTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Ders _ders;
    private readonly Sinav _sinav;

    private class BosCikarici : IBelgeMetinCikaricisi
    {
        public CikarilanBelge Cikar(string dosyaAdi, byte[] veri) => new("", "text/plain");
    }

    public AiAsamaTestleri()
    {
        _ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _sinav = new Sinav
        {
            DersId = _ders.Id, Ad = "Vize", Bicim = SinavBicimi.CokluSecim, SoruSayisi = 4, EnFazlaPuan = 100,
            KitapcikSayisi = 1, SkorlarDagitmaDinamik = true
        };
        _kurum.Db.Sinavlar.Add(_sinav);
        for (var n = 1; n <= 4; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnFazlaSkorlar = 25 });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private SinavKagitServisi Kagitlar => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new BosCikarici());
    private CevapAnahtarServisi Anahtarlar => new(_kurum.Db, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), _kurum.Guncel);
    private CevapAnahtarAyristirmaServisi Ayristirici(IAiIstemcisi ai) => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Kagitlar, ai, Anahtarlar);

    private static string AnahtarJson(params (int N, string Cevap)[] q) => JsonSerializer.Serialize(new
    {
        questions = q.Select(x => new { number = x.N, text = $"Soru {x.N}", options = new[] { "a", "b", "c", "d", "e" }, answer = x.Cevap, points = 0 })
    });

    // ---------- 4.1 ----------

    [Fact]
    public async Task Ayristirilan_anahtar_mi_a_taslak_kadar_duzeltilen_ve_onayli()
    {
        await Kagitlar.MetinAyarlaAsync(_sinav.Id, new SinavKagitMetinIstegi { Metin = "1. ... 2. ... 3. ... 4. ..." }, default);
        // 2. soru yanlış ayrıştırıldı (Z), 3. okunamadı, 4. kağıtta bulunamadı.
        var ayristirici = Ayristirici(new KaydedenAi(AnahtarJson((1, "A"), (2, "Z"), (3, ""))));

        var taslak = await ayristirici.AyristirAsync(_sinav.Id, default);

        Assert.Equal("Taslak", taslak.Durum);
        Assert.Equal(["A", null, null, null], taslak.Sorular.Select(q => q.Cevap));
        Assert.Equal([2, 3, 4], taslak.Sorular.Where(q => q.Sorunlar.Count > 0).Select(q => q.Numara));
        Assert.Contains("Soru metni bulunamadı.", taslak.Sorular[3].Sorunlar);
        Assert.Single(taslak.Uyarilar);
        Assert.Empty(_kurum.Db.CevapAnahtarlari); // taslak puanlamayı etkilemez

        var eksik = await Assert.ThrowsAsync<HataliIstekHatasi>(() => ayristirici.OnaylaAsync(_sinav.Id, default));
        Assert.Contains("2, 3, 4", eksik.Message);

        var duzenlenen = await ayristirici.GuncelleAsync(_sinav.Id, new CevapAnahtarTaslakIstegi
        {
            Sorular = [new() { Numara = 2, Cevap = "c" }, new() { Numara = 3, Cevap = "D" }, new() { Numara = 4, Cevap = "E", Metin = "Dördüncü soru" }]
        }, default);
        Assert.Equal("Edited", duzenlenen.Kaynak);
        Assert.All(duzenlenen.Sorular, q => Assert.Empty(q.Sorunlar));

        var onayli = await ayristirici.OnaylaAsync(_sinav.Id, default);
        Assert.Equal("Onayli", onayli.Durum);
        var anahtar = await Anahtarlar.ListeleAsync(_sinav.Id, default);
        Assert.Equal(["A", "C", "D", "E"], anahtar.Single().Cevaplar);
        Assert.Equal("Dördüncü soru", _kurum.Db.SinavSorulari.AsNoTracking().Single(q => q.SinavId == _sinav.Id && q.Numara == 4).Metin);
        await Assert.ThrowsAsync<CakismaHatasi>(() => ayristirici.OnaylaAsync(_sinav.Id, default));

        // Ayrıştırma, düzeltme ve onay ayrı sürümler olarak durur.
        Assert.Equal(3, _kurum.Db.SurumAnliklari.Count(v => v.Cesit == CevapAnahtarAyristirmaServisi.TaslakCesiti));
    }

    [Fact]
    public async Task Ayristir_gerektirir_kagit_ve_izin()
    {
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Ayristirici(new KaydedenAi("{}")).AyristirAsync(_sinav.Id, default));
        _kurum.Olarak(_kurum.EeOgretmeni);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Ayristirici(new KaydedenAi("{}")).AyristirAsync(_sinav.Id, default));
    }

    // ---------- 4.2 ----------

    [Fact]
    public void Paylar_are_esit_ile_varsayilan_ve_izle_agirliklar()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        Assert.Equal(0.5m, CiktiPaylari.Icin([(a, null), (b, null)])[a]);
        Assert.Equal(0.7m, CiktiPaylari.Icin([(a, 70), (b, 30)])[a]);
        Assert.Equal(1m, CiktiPaylari.Icin([(a, null)])[a]);
    }

    [Fact]
    public async Task Coklu_cikti_soru_skorlar_are_paylasilan_olmadan_cift_sayim()
    {
        var o1 = new OgrenmeCiktisi { DersId = _ders.Id, Numara = 1, Aciklama = "Bir" };
        var o2 = new OgrenmeCiktisi { DersId = _ders.Id, Numara = 2, Aciklama = "İki" };
        _kurum.Db.OgrenmeCiktilari.AddRange(o1, o2);
        var q = _kurum.Db.SinavSorulari.Where(x => x.SinavId == _sinav.Id).OrderBy(x => x.Numara).ToList();
        // S1 → ÖÇ1, S2 → ÖÇ2, S3 → ÖÇ1 (%70, birincil) + ÖÇ2 (%30). S4 eşleştirilmedi.
        _kurum.Db.SoruCiktilari.AddRange(
            new SoruCiktisi { SinavSoruId = q[0].Id, OgrenmeCiktiId = o1.Id },
            new SoruCiktisi { SinavSoruId = q[1].Id, OgrenmeCiktiId = o2.Id });
        await _kurum.Db.SaveChangesAsync();
        var eslestirme = new CiktiEslestirmeServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Kagitlar, new KaydedenAi("{}"));
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => eslestirme.SoruCiktilariAyarlaAsync(_sinav.Id, 3,
            new SoruCiktilariIstegi { CiktiIdler = [o1.Id, o2.Id], Agirliklar = new() { [o1.Id] = 70, [o2.Id] = 20 } }, default));
        var dto = await eslestirme.SoruCiktilariAyarlaAsync(_sinav.Id, 3,
            new SoruCiktilariIstegi { CiktiIdler = [o1.Id, o2.Id], BirincilCiktiId = o1.Id, Agirliklar = new() { [o1.Id] = 70, [o2.Id] = 30 } }, default);
        var baglantilar = dto.Sorular.Single(x => x.Numara == 3).Ciktilar;
        Assert.Equal([(true, 70m), (false, 30m)], baglantilar.Select(l => (l.BirincilMi, l.Pay)));

        // Bir öğrenci: S1 tam, S2 0, S3 tam (25), S4 0.
        var s = new Ogrenci { OgrenciNo = "100000001", TamAd = "Ali Veli" };
        _kurum.Db.Ogrenciler.Add(s);
        var r = new SinavSonucu { SinavId = _sinav.Id, OgrenciId = s.Id, Katilim = KatilimDurumu.Katildi, HamPuan = 50 };
        r.Cevaplar.Add(new SinavCevabi { SinavSoruId = q[0].Id, Puan = 25, VerilenSecenek = "A" });
        r.Cevaplar.Add(new SinavCevabi { SinavSoruId = q[1].Id, Puan = 0, VerilenSecenek = "B" });
        r.Cevaplar.Add(new SinavCevabi { SinavSoruId = q[2].Id, Puan = 25, VerilenSecenek = "C" });
        r.Cevaplar.Add(new SinavCevabi { SinavSoruId = q[3].Id, Puan = 0, VerilenSecenek = "D" });
        _kurum.Db.SinavSonuclari.Add(r);
        await _kurum.Db.SaveChangesAsync();

        var rapor = await new RaporServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi("{}"), _kurum.Kurallar)
            .KurAsync(_sinav.Id, default);

        var oc1 = rapor.Ciktilar.Single(o => o.Numara == 1);
        var oc2 = rapor.Ciktilar.Single(o => o.Numara == 2);
        Assert.Equal(42.5m, oc1.Skorlar);                 // 25 + 0,7 × 25
        Assert.Equal(32.5m, oc2.Skorlar);                 // 25 + 0,3 × 25
        Assert.Equal(100m, oc1.BasariOrani);             // (25 + 17,5) / 42,5
        Assert.Equal(23.1m, oc2.BasariOrani);            // 7,5 / 32,5
        Assert.Equal(75m, rapor.CiktiToplamlari!.EslenenSkorlar);
        Assert.Equal(rapor.CiktiToplamlari.EslenenSkorlar, rapor.CiktiToplamlari.AtfedilenSkorlar); // çift sayım yok
        Assert.Equal(66.7m, rapor.CiktiToplamlari.GenelBasari); // 50 / 75
    }

    // ---------- 4.3 ----------

    [Fact]
    public void Karart_kaldirir_ogrenci_numaralar_adlar_epostalar_ve_idler()
    {
        var ogrenciler = new List<(string, string)> { ("203301017", "Merve Aydın"), ("203301018", "Ali Can Yılmaz") };
        var metin = "Kağıt: Merve  Aydın (203301017), ALİ CAN YILMAZ, ali@ogr.edu.tr, TC 12345678901, no 2033010199.";

        var karartilmis = AiGizliligi.Karart(metin, ogrenciler);

        Assert.False(AiGizliligi.KisiselVeriIcerir(karartilmis, ogrenciler), karartilmis);
        Assert.Contains(AiGizliligi.AdMaskelemesi, karartilmis);
        Assert.Contains(AiGizliligi.OgrenciNoMaskeleme, karartilmis);
        Assert.Contains(AiGizliligi.EpostaMaskelemesi, karartilmis);
        Assert.Contains(AiGizliligi.IdMaskelemesi, karartilmis);
    }

    [Theory]
    [InlineData("Ad Soyad: Deniz Yıldız  No: 1", "Ad Soyad: [ÖĞRENCİ]  No: 1")]
    [InlineData("ADI SOYADI:Deniz Yıldız\n1. Soru", "ADI SOYADI:[ÖĞRENCİ]\n1. Soru")]
    [InlineData("Öğrenci adı: Deniz", "Öğrenci adı: [ÖĞRENCİ]")]
    [InlineData("İsim: Deniz Yıldız Numara: 5", "İsim: [ÖĞRENCİ] Numara: 5")]
    public void Etiketli_ad_ait_listesiz_ogrenci_mi_maskeli(string metin, string beklenen)
    {
        var karartilmis = AiGizliligi.Karart(metin, []);
        Assert.Equal(beklenen, karartilmis);
        Assert.True(AiGizliligi.KisiselVeriIcerir(metin, []));
        Assert.False(AiGizliligi.KisiselVeriIcerir(karartilmis, []));
    }

    [Theory]
    [InlineData("Adı Soyadı: ............  Numarası: ..........")]
    [InlineData("Adı Soyadı: Numarası:\n1. Olasılık nedir?")]
    public void Bos_sinav_ustBilgi_mi_degil_kisisel_veri(string metin) =>
        Assert.False(AiGizliligi.KisiselVeriIcerir(metin, []), AiGizliligi.Karart(metin, []));

    [Fact]
    public async Task Istekler_icin_ai_tasi_yok_kisisel_veri()
    {
        var s = new Ogrenci { OgrenciNo = "203301099", TamAd = "Zeynep Kara" };
        _kurum.Db.Ogrenciler.Add(s);
        _kurum.Db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = _sinav.Id, OgrenciId = s.Id });
        await _kurum.Db.SaveChangesAsync();
        // Öğretim elemanı yanlışlıkla öğrencinin cevap kağıdını yükledi.
        await Kagitlar.MetinAyarlaAsync(_sinav.Id, new SinavKagitMetinIstegi { Metin = "Ad: Zeynep Kara No: 203301099 zeynep@ogr.edu.tr\n1. Soru" }, default);
        var ai = new KaydedenAi(AnahtarJson((1, "A")));

        await Ayristirici(ai).AyristirAsync(_sinav.Id, default);

        var gonderilen = ai.Istekler.Single();
        var ogrenciler = await AiGizliligi.OgrencilerAsync(_kurum.Db, _sinav.Id, default);
        Assert.False(AiGizliligi.KisiselVeriIcerir(gonderilen.SistemIstemi + gonderilen.KullaniciIstemi, ogrenciler));
        Assert.DoesNotContain("Zeynep", gonderilen.KullaniciIstemi);
        Assert.DoesNotContain("203301099", gonderilen.KullaniciIstemi);
    }
}
