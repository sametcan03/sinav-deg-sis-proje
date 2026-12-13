using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Outcomes;
using Sds.Core.Entities;

namespace Sds.Application.Tests;

/// <summary>2.3 Öğrenme çıktısı sürümleri: soruya bağlı çıktı değişince yeni sürüm açılır, eski sınav eskisinde kalır.</summary>
public class CiktiSurumTestleri
{
    private readonly TestKurumu _kurum = new();

    private class BosCikarici : IBelgeMetinCikaricisi
    {
        public CikarilanBelge Cikar(string dosyaAdi, byte[] veri) => new("", "text/plain");
    }

    private CiktiServisi Ciktilar => new(_kurum.Db, _kurum.Kapsam, new BosCikarici());

    private (Ders Ders, OgrenmeCiktisi Cikti, SinavSorusu Soru) BagliCikti()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        var cikti = new OgrenmeCiktisi { DersId = ders.Id, Numara = 1, Aciklama = "Eski metin" };
        var sinav = _kurum.Sinav(ders);
        var soru = new SinavSorusu { SinavId = sinav.Id, Numara = 1, EnFazlaSkorlar = 10 };
        _kurum.Db.AddRange(cikti, soru, new SoruCiktisi { SinavSoruId = soru.Id, OgrenmeCiktiId = cikti.Id });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
        return (ders, cikti, soru);
    }

    [Fact]
    public async Task Degisen_a_bagli_cikti_olusturur_a_yeni_surum()
    {
        var (ders, cikti, _) = BagliCikti();

        var guncellenen = await Ciktilar.GuncelleAsync(ders.Id, cikti.Id,
            new OgrenmeCiktiIstegi { Aciklama = "Yeni metin" }, default);

        Assert.NotEqual(cikti.Id, guncellenen.Id);
        Assert.Equal("Yeni metin", guncellenen.Aciklama);
        _kurum.Db.ChangeTracker.Clear();
        var eski = _kurum.Db.OgrenmeCiktilari.Single(o => o.Id == cikti.Id);
        Assert.Equal("Eski metin", eski.Aciklama);
        Assert.Equal(guncellenen.Id, eski.DegistirenId);
        Assert.Equal(cikti.Id, _kurum.Db.SoruCiktilari.Single().OgrenmeCiktiId); // eski sınav eski sürümde
    }

    [Fact]
    public async Task Ders_listeler_yalniz_guncel_surumler()
    {
        var (ders, cikti, _) = BagliCikti();
        await Ciktilar.GuncelleAsync(ders.Id, cikti.Id, new OgrenmeCiktiIstegi { Aciklama = "Yeni metin" }, default);

        var listeleme = await Ciktilar.ListeleAsync(ders.Id, default);

        Assert.Equal(["Yeni metin"], listeleme.Select(o => o.Aciklama));
        Assert.Equal(0, listeleme[0].BagliSoruSayisi);
    }

    [Fact]
    public async Task Bagsiz_cikti_mi_duzenlenen_icinde_yerlestir()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        var cikti = new OgrenmeCiktisi { DersId = ders.Id, Numara = 1, Aciklama = "Eski" };
        _kurum.Db.Add(cikti);
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);

        var guncellenen = await Ciktilar.GuncelleAsync(ders.Id, cikti.Id, new OgrenmeCiktiIstegi { Aciklama = "Yeni" }, default);

        Assert.Equal(cikti.Id, guncellenen.Id);
        Assert.Single(_kurum.Db.OgrenmeCiktilari);
    }

    [Fact]
    public async Task Bagli_cikti_numara_yapamaz_degisiklik()
    {
        var (ders, cikti, _) = BagliCikti();

        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Ciktilar.GuncelleAsync(ders.Id, cikti.Id,
            new OgrenmeCiktiIstegi { Numara = 5, Aciklama = "Eski metin" }, default));
    }

    [Fact]
    public async Task Eski_surum_yapamaz_be_duzenlenen_yeniden()
    {
        var (ders, cikti, _) = BagliCikti();
        await Ciktilar.GuncelleAsync(ders.Id, cikti.Id, new OgrenmeCiktiIstegi { Aciklama = "Yeni metin" }, default);

        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Ciktilar.GuncelleAsync(ders.Id, cikti.Id,
            new OgrenmeCiktiIstegi { Aciklama = "Başka" }, default));
    }
}
