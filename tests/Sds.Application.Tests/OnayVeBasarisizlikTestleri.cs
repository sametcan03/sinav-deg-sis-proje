using Sds.Application.Approvals;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.OpticalTemplates;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>Onay akışları, devamsızlık/imza işaretleri ve ekrandan cevap girişi.</summary>
public class OnayVeBasarisizlikTestleri
{
    private readonly TestKurumu _kurum = new();

    private OnayServisi Onaylar => new(_kurum.Db, _kurum.Guncel, _kurum.Kurum, _kurum.Dersler,
        new OptikSablonServisi(_kurum.Db, _kurum.Guncel));

    private DersIstegi YeniDers(string kod) => new() { Kod = kod, Ad = "Talep", AkademikDonemId = _kurum.TeknikDonemi.Id };

    [Fact]
    public async Task Ders_istek_gider_icin_kendi_bolum_baskan_ve_olusturur_ders_uzerinde_onay()
    {
        _kurum.Olarak(_kurum.CsOgretmeni);
        var istek = await Onaylar.IstekDersiAsync(YeniDers("REQ1"), "not", default);
        Assert.Equal("Bekleyen", istek.Durum);

        _kurum.Olarak(_kurum.EeBaskani);
        Assert.Empty(await Onaylar.GelenKutusuAsync(true, default));
        await Assert.ThrowsAsync<YasakHatasi>(() => Onaylar.OnaylaAsync(istek.Id, default));

        _kurum.Olarak(_kurum.CsBaskani);
        Assert.Single(await Onaylar.GelenKutusuAsync(true, default));
        var onayli = await Onaylar.OnaylaAsync(istek.Id, default);
        Assert.Equal("Onayli", onayli.Durum);
        var ders = _kurum.Db.Dersler.Single(c => c.Id == onayli.SonucId);
        Assert.Equal(_kurum.Cs.Id, ders.BolumId);
        Assert.Contains(_kurum.Db.DersOgretimElemanlari, ci => ci.DersId == ders.Id && ci.KullaniciId == _kurum.CsOgretmeni.Id && ci.Rol == DersRolu.Sorumlu);
        await Assert.ThrowsAsync<CakismaHatasi>(() => Onaylar.OnaylaAsync(istek.Id, default));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kısa")]
    public async Task Ret_gerektirir_a_gerekce(string? gerekce)
    {
        _kurum.Olarak(_kurum.CsOgretmeni);
        var istek = await Onaylar.IstekDersiAsync(YeniDers("REQ2"), null, default);
        _kurum.Olarak(_kurum.CsBaskani);
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Onaylar.ReddetAsync(istek.Id, gerekce, default));
        var reddedilen = await Onaylar.ReddetAsync(istek.Id, "Programda yok.", default);
        Assert.Equal("Reddedilen", reddedilen.Durum);
        Assert.Equal("Programda yok.", reddedilen.RetGerekcesi);
    }

    [Fact]
    public async Task Optik_istek_mi_kararlastirilan_ile_the_fakulte_dekan()
    {
        _kurum.Olarak(_kurum.CsOgretmeni);
        var govde = new OptikSablonIstegi
        {
            Ad = "Talep şablonu", OgrenciNoBaslatma = 1, OgrenciNoBitis = 10, TamAdBaslatmasi = 11, TamAdBitisi = 30,
            KitapcikBaslatmasi = 31, KitapcikBitisi = 31, CevaplarBaslatmasi = 32
        };
        var istek = await Onaylar.IstekOptikSablonAsync(null, govde, null, default);

        _kurum.Olarak(_kurum.CsBaskani);
        await Assert.ThrowsAsync<YasakHatasi>(() => Onaylar.OnaylaAsync(istek.Id, default));
        _kurum.Olarak(_kurum.EngDekani);
        await Assert.ThrowsAsync<YasakHatasi>(() => Onaylar.OnaylaAsync(istek.Id, default));
        _kurum.Olarak(_kurum.TeknikDekani);
        var onayli = await Onaylar.OnaylaAsync(istek.Id, default);
        Assert.Contains(_kurum.Db.OptikSablonlar, t => t.Id == onayli.SonucId && t.Ad == "Talep şablonu");
    }

    [Fact]
    public async Task Basarisizlik_isaretle_zorlar_enDusuk_harf_ve_kaldirma_geriYukler_it()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        var ogrenci = new Ogrenci { OgrenciNo = "800000001", TamAd = "Devamsız Öğrenci" };
        _kurum.Db.Ogrenciler.Add(ogrenci);
        foreach (var tur in new[] { SinavTuru.Vize, SinavTuru.Final })
        {
            var sinav = new Sinav { DersId = ders.Id, Ad = tur.ToString(), Tur = tur, Bicim = SinavBicimi.AcikBiten, SoruSayisi = 1, EnFazlaPuan = 100 };
            _kurum.Db.Sinavlar.Add(sinav);
            _kurum.Db.SinavSonuclari.Add(new SinavSonucu { SinavId = sinav.Id, OgrenciId = ogrenci.Id, Katilim = KatilimDurumu.Katildi, HamPuan = 90, FinalPuani = 90 });
        }
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
        var donemler = new DonemRaporServisi(_kurum.Db, _kurum.Kapsam, _kurum.Kurallar,
            new RaporServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi("{}"), _kurum.Kurallar));
        var basarisizliklar = new DersBasarisizlikServisi(_kurum.Db, _kurum.Kapsam, _kurum.Guncel);

        Assert.True((await donemler.KurAsync(ders.Id, default)).Ogrenciler.Single().Gecen);
        var isaretleme = await basarisizliklar.IsaretleAsync(ders.Id, new DersBasarisizlikIstegi { OgrenciNo = "800000001", Cesit = DersKalmaTuru.EksikImza }, default);
        var basarisiz = (await donemler.KurAsync(ders.Id, default)).Ogrenciler.Single();
        Assert.False(basarisiz.Gecen);
        Assert.Equal("FF", basarisiz.Harf);
        Assert.Equal("EksikImza", basarisiz.BasarisizmaCesiti);
        Assert.Contains("İmza kağıdında eksik", basarisiz.Not);

        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            basarisizliklar.IsaretleAsync(ders.Id, new DersBasarisizlikIstegi { OgrenciNo = "999" }, default));
        _kurum.Olarak(_kurum.CsBaskani);
        await Assert.ThrowsAsync<YasakHatasi>(() => basarisizliklar.KaldirAsync(ders.Id, isaretleme.Id, default));

        _kurum.Olarak(_kurum.CsOgretmeni);
        await basarisizliklar.KaldirAsync(ders.Id, isaretleme.Id, default);
        Assert.True((await donemler.KurAsync(ders.Id, default)).Ogrenciler.Single().Gecen);
    }

    [Theory]
    [InlineData("abc", 5, "ABC--")]
    [InlineData("a b-c", 5, "A-B-C")]
    [InlineData("", 3, "---")]
    public void Elle_cevaplar_are_normal(string girdi, int sayi, string beklenen) =>
        Assert.Equal(beklenen, SonucServisi.CevaplarNormallestir(girdi, sayi, 5));

    [Theory]
    [InlineData("ABCDEF", 5)] // fazla cevap
    [InlineData("ABX", 5)]    // geçersiz şık
    [InlineData("F", 5)]      // 5 seçenekte F yok
    public void Gecersiz_elle_cevaplar_are_reddedilen(string girdi, int sayi) =>
        Assert.Throws<HataliIstekHatasi>(() => SonucServisi.CevaplarNormallestir(girdi, sayi, 5));
}
