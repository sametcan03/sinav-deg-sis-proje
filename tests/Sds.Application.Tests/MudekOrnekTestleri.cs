using Sds.Application.Common;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Xunit;

namespace Sds.Application.Tests;

/// <summary>MÜDEK örnek kâğıtları (§6): yüksek, orta, düşük başarı gruplarından seçilen sayıda kâğıt; soru bazında cevap, puan, doğru/yanlış.</summary>
public class MudekOrnekTestleri
{
    private readonly TestKurumu _kurum = new();

    private MudekOrnekServisi Servis => new(_kurum.Db, _kurum.Kapsam);

    private (Ders Ders, Sinav Sinav) Hazirla(params decimal[] puanlar)
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        var sinav = _kurum.Sinav(ders);
        var s1 = new SinavSorusu { SinavId = sinav.Id, Numara = 1, EnYuksekPuan = 50 };
        var s2 = new SinavSorusu { SinavId = sinav.Id, Numara = 2, EnYuksekPuan = 50 };
        _kurum.Db.SinavSorulari.AddRange(s1, s2);
        for (var i = 0; i < puanlar.Length; i++)
        {
            var ogrenci = new Ogrenci { OgrenciNo = $"90000000{i}", TamAd = $"Öğrenci {i}" };
            _kurum.Db.Ogrenciler.Add(ogrenci);
            var sonuc = new SinavSonucu { SinavId = sinav.Id, OgrenciId = ogrenci.Id, Katilim = KatilimDurumu.Katildi, HamPuan = puanlar[i], FinalPuani = puanlar[i] };
            _kurum.Db.SinavSonuclari.Add(sonuc);
            _kurum.Db.SinavCevaplari.Add(new SinavCevabi { SinavSonucId = sonuc.Id, SinavSoruId = s1.Id, Puan = Math.Min(50, puanlar[i]) });
            _kurum.Db.SinavCevaplari.Add(new SinavCevabi { SinavSonucId = sonuc.Id, SinavSoruId = s2.Id, Puan = Math.Max(0, puanlar[i] - 50) });
        }
        // Sınava girmeyen öğrenci seçime katılmaz.
        var girmeyen = new Ogrenci { OgrenciNo = "900000099", TamAd = "Girmeyen" };
        _kurum.Db.Ogrenciler.Add(girmeyen);
        _kurum.Db.SinavSonuclari.Add(new SinavSonucu { SinavId = sinav.Id, OgrenciId = girmeyen.Id, Katilim = KatilimDurumu.Devamsiz });
        _kurum.Db.SaveChanges();
        return (ders, sinav);
    }

    [Fact]
    public async Task En_iyi_ortalamaya_en_yakin_ve_en_kotu_kagit_secilir()
    {
        var (ders, _) = Hazirla(90, 40, 62, 10, 70); // ortalama 54,4 → en yakın 62
        _kurum.Olarak(_kurum.CsOgretmeni);

        var sinav = Assert.Single((await Servis.DersAsync(ders.Id, default)).Sinavlar);

        Assert.Equal(5, sinav.KatilanSayi);
        Assert.Equal(["EnIyi", "Ortalama", "EnKotu"], sinav.Kagitlar.Select(k => k.Cesit));
        Assert.Equal([90m, 62m, 10m], sinav.Kagitlar.Select(k => k.Puan));
        var enIyi = sinav.Kagitlar[0];
        Assert.Equal("900000000", enIyi.OgrenciNo);
        Assert.Equal([50m, 40m], enIyi.Sorular.Select(q => q.Puan));
        Assert.All(enIyi.Sorular, q => Assert.Equal(50m, q.EnYuksekPuan));
        Assert.Equal(["Dogru", "Kismi"], enIyi.Sorular.Select(q => q.Sonuc));
        Assert.Equal(["Kismi", "Yanlis"], sinav.Kagitlar[2].Sorular.Select(q => q.Sonuc)); // 10 puan: 10/50 ve 0/50
    }

    [Theory]
    [InlineData(16.6667, 16.667, "Dogru")]
    [InlineData(16.6666, 16.6667, "Dogru")]
    [InlineData(16.5, 16.6667, "Kismi")]
    public void Yuvarlanmis_tam_puan_dogru_sayilir(decimal puan, decimal enYuksek, string beklenen) =>
        Assert.Equal(beklenen, MudekSoruDto.SonucBul("A", puan, enYuksek, true));

    [Fact]
    public async Task Ogretim_elemani_grup_basina_ogrenci_sayisini_belirler()
    {
        var (ders, _) = Hazirla(95, 85, 75, 60, 55, 50, 45, 30, 20, 5); // ortalama 52
        _kurum.Olarak(_kurum.CsOgretmeni);

        var o = await Servis.DersAsync(ders.Id, default, yuksek: 2, orta: 3, dusuk: 2);
        var k = Assert.Single(o.Sinavlar).Kagitlar;

        Assert.Equal((2, 3, 2), (o.Yuksek, o.Orta, o.Dusuk));
        Assert.Equal([95m, 85m], k.Where(x => x.Cesit == "EnIyi").Select(x => x.Puan));
        Assert.Equal([55m, 50m, 45m], k.Where(x => x.Cesit == "Ortalama").Select(x => x.Puan));
        Assert.Equal([5m, 20m], k.Where(x => x.Cesit == "EnKotu").Select(x => x.Puan));
        Assert.Equal(["Yüksek başarı 1", "Yüksek başarı 2"], k.Where(x => x.Cesit == "EnIyi").Select(x => x.Etiket));
        Assert.Equal(7, k.Select(x => x.OgrenciNo).Distinct().Count());

        // Katılan azsa gruplar örtüşmez, eksik kalır; grup 0 olabilir; sınırın dışı reddedilir.
        var az = Assert.Single((await Servis.DersAsync(ders.Id, default, yuksek: 6, orta: 6, dusuk: 6)).Sinavlar).Kagitlar;
        Assert.Equal((6, 4, 0), (az.Count(x => x.Cesit == "EnIyi"), az.Count(x => x.Cesit == "EnKotu"), az.Count(x => x.Cesit == "Ortalama")));
        Assert.DoesNotContain(Assert.Single((await Servis.DersAsync(ders.Id, default, orta: 0)).Sinavlar).Kagitlar, x => x.Cesit == "Ortalama");
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Servis.DersAsync(ders.Id, default, yuksek: 21));
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Servis.DersAsync(ders.Id, default, dusuk: -1));
    }

    [Fact]
    public async Task Iki_ogrencide_ortalama_kagit_yok_ve_ayni_ogrenci_iki_kez_secilmez()
    {
        var (ders, _) = Hazirla(80, 20);
        _kurum.Olarak(_kurum.CsOgretmeni);

        var kagitlar = Assert.Single((await Servis.DersAsync(ders.Id, default)).Sinavlar).Kagitlar;

        Assert.Equal(["EnIyi", "EnKotu"], kagitlar.Select(k => k.Cesit));
        Assert.Equal(2, kagitlar.Select(k => k.OgrenciNo).Distinct().Count());
    }

    [Fact]
    public async Task Dersi_goremeyen_ulasamaz_belge_uretilir()
    {
        var (ders, _) = Hazirla(90, 50, 10);
        _kurum.Olarak(_kurum.CsBaskani); // rapor Bölüm Başkanlığına gönderilmedi
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Servis.DersAsync(ders.Id, default));
        _kurum.Olarak(_kurum.TeknikDekani);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Servis.DersAsync(ders.Id, default));

        _kurum.Olarak(_kurum.CsOgretmeni);
        var belge = MudekOrnekServisi.Belge(new RaporUstBilgiDto("2025-2026", "Güz", "Bilgisayar", "Ders", "Hoca", "Vize", DateTime.UtcNow), await Servis.DersAsync(ders.Id, default));
        Assert.Contains(belge.Bolumler, b => b.AltBaslik.Contains("Yüksek başarı 1"));
        Assert.Contains(belge.Bolumler, b => b.AltBaslik.Contains("Orta başarı 1"));
    }
}
