using Sds.Application.Common;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Xunit;

namespace Sds.Application.Tests;

/// <summary>MÜDEK örnek kâğıtları: en iyi, ortalamaya en yakın ve en kötü kâğıt; soru bazında cevap ve puan.</summary>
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
        _kurum.Olarak(_kurum.CsBaskani); // sorumlu hoca izin vermedi
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Servis.DersAsync(ders.Id, default));
        _kurum.Olarak(_kurum.TeknikDekani);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Servis.DersAsync(ders.Id, default));

        _kurum.Olarak(_kurum.CsOgretmeni);
        var belge = MudekOrnekServisi.Belge(new RaporUstBilgiDto("2025-2026", "Güz", "Bilgisayar", "Ders", "Hoca", "Vize", DateTime.UtcNow), await Servis.DersAsync(ders.Id, default));
        Assert.Contains(belge.Bolumler, b => b.AltBaslik.Contains("En iyi kâğıt"));
        Assert.Contains(belge.Bolumler, b => b.AltBaslik.Contains("Ortalama kâğıt"));
    }
}
