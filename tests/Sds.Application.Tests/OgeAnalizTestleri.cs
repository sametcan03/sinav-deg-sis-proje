using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 5.1 "Doğru/yanlış/boş oranları, şık tercihleri, açık uçlu puan dağılımı; yeterli veri varsa madde güçlük ve ayırt
/// edicilik." 5.2 "Ölçen soru sayısı, toplam puan, başarı oranı, ilişkili öğrenci sayısı; ... Başarı eşikleri
/// ayarlanabilir; hiç ölçülmeyen çıktılar 'Ölçülmedi / Yetersiz veri' olarak işaretlenir."
/// </summary>
public class OgeAnalizTestleri
{
    private readonly TestKurumu _kurum = new();
    private RaporServisi Raporlar => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi("{}"), _kurum.Kurallar);

    /// <summary>
    /// İki soruluk sınav (anahtar A A). n öğrenci; k. öğrenci (0'dan) S1'i k &lt; correct1, S2'yi k &lt; correct2 ise doğru yapar.
    /// Puana göre sıralı: üst grup ilk öğrenciler.
    /// </summary>
    private Sinav CoktanSecmeliSinavi(int ogrenciler, int dogru1, int dogru2, bool baglantiIkinciCikti = true)
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        var sinav = new Sinav { DersId = ders.Id, Ad = "Vize", Bicim = SinavBicimi.CokluSecim, SoruSayisi = 2, EnFazlaPuan = 2, KitapcikSayisi = 1 };
        _kurum.Db.Sinavlar.Add(sinav);
        var qs = Enumerable.Range(1, 2).Select(n => new SinavSorusu { SinavId = sinav.Id, Numara = n, EnFazlaSkorlar = 1 }).ToList();
        _kurum.Db.SinavSorulari.AddRange(qs);
        var anahtar = new CevapAnahtari { SinavId = sinav.Id, Kitapcik = "A" };
        anahtar.Ogeler.Add(new CevapAnahtarOgesi { CevapAnahtarId = anahtar.Id, Konum = 1, DogruSecenekler = "A" });
        anahtar.Ogeler.Add(new CevapAnahtarOgesi { CevapAnahtarId = anahtar.Id, Konum = 2, DogruSecenekler = "A" });
        _kurum.Db.CevapAnahtarlari.Add(anahtar);
        var o1 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 1, Aciklama = "Bir" };
        var o2 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 2, Aciklama = "İki" };
        var o3 = new OgrenmeCiktisi { DersId = ders.Id, Numara = 3, Aciklama = "Hiç ölçülmeyen" };
        _kurum.Db.OgrenmeCiktilari.AddRange(o1, o2, o3);
        _kurum.Db.SoruCiktilari.Add(new SoruCiktisi { SinavSoruId = qs[0].Id, OgrenmeCiktiId = o1.Id });
        if (baglantiIkinciCikti)
            _kurum.Db.SoruCiktilari.Add(new SoruCiktisi { SinavSoruId = qs[1].Id, OgrenmeCiktiId = o2.Id });
        for (var k = 0; k < ogrenciler; k++)
        {
            var ogrenci = new Ogrenci { OgrenciNo = $"2033{k:00000}", TamAd = $"Öğrenci {k}" };
            _kurum.Db.Ogrenciler.Add(ogrenci);
            var r = new SinavSonucu { SinavId = sinav.Id, OgrenciId = ogrenci.Id, Katilim = KatilimDurumu.Katildi };
            r.Cevaplar.Add(new SinavCevabi { SinavSoruId = qs[0].Id, VerilenSecenek = k < dogru1 ? "A" : "B", Puan = k < dogru1 ? 1 : 0 });
            r.Cevaplar.Add(new SinavCevabi { SinavSoruId = qs[1].Id, VerilenSecenek = k < dogru2 ? "A" : "C", Puan = k < dogru2 ? 1 : 0 });
            r.HamPuan = r.Cevaplar.Sum(a => a.Puan);
            _kurum.Db.SinavSonuclari.Add(r);
        }
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
        return sinav;
    }

    [Fact]
    public async Task Gucluk_ve_ayirtEdicilik_gerek_yeterli_ogrenciler()
    {
        var r = await Raporlar.KurAsync(CoktanSecmeliSinavi(9, 6, 3).Id, default);

        Assert.All(r.Sorular, q =>
        {
            Assert.Null(q.Gucluk);
            Assert.Null(q.AyirtEdicilik);
            Assert.Equal(RaporServisi.YetersizVeri, q.GuclukDuzeyi);
            Assert.Equal(RaporServisi.YetersizVeri, q.AyirtEdicilikDuzeyi);
        });
        Assert.Equal(66.7m, r.Sorular[0].DogruOran); // oranlar yine hesaplanır
        Assert.Contains(r.Uyarilar, w => w.Contains("en az 10 öğrenci"));
    }

    [Fact]
    public async Task Gucluk_ve_ayirtEdicilik_ile_on_ogrenciler()
    {
        // 10 öğrenci, gruplar 3'er kişi. S1: 7 doğru (üst 3/3, alt 0/3); S2: 2 doğru (üst 2/3, alt 0/3).
        var r = await Raporlar.KurAsync(CoktanSecmeliSinavi(10, 7, 2).Id, default);
        var (q1, q2) = (r.Sorular[0], r.Sorular[1]);

        Assert.Equal(0.70m, q1.Gucluk);
        Assert.Equal("Kolay", q1.GuclukDuzeyi);
        Assert.Equal(1.00m, q1.AyirtEdicilik);
        Assert.Equal("Çok iyi", q1.AyirtEdicilikDuzeyi);
        Assert.Equal(0.20m, q2.Gucluk);
        Assert.Equal("Zor", q2.GuclukDuzeyi);
        Assert.Equal(0.67m, q2.AyirtEdicilik);
        Assert.DoesNotContain(r.Uyarilar, w => w.Contains("en az 10 öğrenci"));
    }

    [Theory]
    [InlineData(0.10, "Çok zor")]
    [InlineData(0.39, "Zor")]
    [InlineData(0.50, "Orta")]
    [InlineData(0.79, "Kolay")]
    [InlineData(0.80, "Çok kolay")]
    public void Gucluk_duzeyler(double p, string duzey) => Assert.Equal(duzey, RaporServisi.GuclukDuzeyi((decimal)p));

    [Theory]
    [InlineData(-0.1, "Negatif")]
    [InlineData(0.1, "Zayıf")]
    [InlineData(0.25, "Düzeltilmeli")]
    [InlineData(0.35, "İyi")]
    [InlineData(0.40, "Çok iyi")]
    public void AyirtEdicilik_duzeyler(double d, string duzey) => Assert.Equal(duzey, RaporServisi.AyirtEdicilikDuzeyi((decimal)d));

    [Fact]
    public async Task Cikti_gosterir_ogrenci_sayi_ve_olculmemis_veya_yetersiz_veri()
    {
        var r = await Raporlar.KurAsync(CoktanSecmeliSinavi(10, 7, 2).Id, default);
        var (o1, o3) = (r.Ciktilar.Single(o => o.Kod == "ÖÇ1"), r.Ciktilar.Single(o => o.Kod == "ÖÇ3"));
        Assert.Equal([1], o1.SoruNumaralari);   // ölçen soru sayısı
        Assert.Equal(1m, o1.Skorlar);             // toplam puan
        Assert.Equal(70m, o1.BasariOrani);
        Assert.Equal(10, o1.OgrenciSayisi);       // ilişkili öğrenci
        Assert.Equal("Ölçülmedi", o3.Duzey);
        Assert.Equal(0, o3.OgrenciSayisi);

        // Soru var ama sonuç yok: "Yetersiz veri".
        var bos = await Raporlar.KurAsync(CoktanSecmeliSinavi(0, 0, 0).Id, default);
        Assert.Equal(RaporServisi.YetersizVeri, bos.Ciktilar.Single(o => o.Kod == "ÖÇ1").Duzey);
        Assert.Equal("Ölçülmedi", bos.Ciktilar.Single(o => o.Kod == "ÖÇ3").Duzey);
    }

    [Fact]
    public async Task Cikti_esikler_izle_the_kurallar()
    {
        _kurum.TeknikKurallari.CiktiZayifEsik = 75;
        _kurum.TeknikKurallari.CiktiIyiEsik = 90;
        _kurum.Db.SaveChanges();

        var r = await Raporlar.KurAsync(CoktanSecmeliSinavi(10, 7, 2).Id, default);
        var o1 = r.Ciktilar.Single(o => o.Kod == "ÖÇ1");
        Assert.Equal(75m, o1.Esik);
        Assert.Equal("Yetersiz", o1.Duzey);                    // %70 < 75
        Assert.Equal(30m, o1.EsikOraniAltindaOgrenciler);       // 3 öğrenci S1'i yanlış yaptı
        Assert.Equal(75m, r.Ciktilar.Single(o => o.Kod == "ÖÇ3").Esik);
    }
}
