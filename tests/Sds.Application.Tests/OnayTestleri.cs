using Sds.Application.Approvals;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.OpticalTemplates;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>Onay akışları ve ekrandan cevap girişi.</summary>
public class OnayTestleri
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
            Ad = "Talep şablonu", OgrenciNoBaslangic = 1, OgrenciNoBitis = 10, TamAdBaslangic = 11, TamAdBitis = 30,
            KitapcikBaslangic = 31, KitapcikBitis = 31, CevaplarBaslangic = 32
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
