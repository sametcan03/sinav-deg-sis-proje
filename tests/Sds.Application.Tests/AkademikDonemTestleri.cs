using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Terms;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>1.2 Akademik dönem: fakülteye bağlı dönemler; kapalı ve arşivdeki dönemde veri değişmez.</summary>
public class AkademikDonemTestleri
{
    private readonly TestKurumu _kurum = new();
    private AkademikDonemServisi Donemler => new(_kurum.Db, _kurum.Kurum, _kurum.Kurallar);

    private AkademikDonem Donem(DonemDurumu durum, Fakulte? fakulte = null, Donem sezon = Core.Enums.Donem.Bahar)
    {
        var donem = new AkademikDonem
        {
            FakulteId = (fakulte ?? _kurum.Teknik).Id, Yil = "2026-2027", Sezon = sezon, Durum = durum,
            NotlandirmaKuralSetId = (fakulte ?? _kurum.Teknik) == _kurum.Eng ? _kurum.EngKurallari.Id : _kurum.TeknikKurallari.Id
        };
        _kurum.Db.AkademikDonemler.Add(donem);
        _kurum.Db.SaveChanges();
        return donem;
    }

    // ---------- Dönem yaşam döngüsü ----------

    [Fact]
    public async Task Dekan_acar_donem_icinde_kendi_fakulte()
    {
        var olusturulan = await Donemler.OlusturAsync(new AkademikDonemIstegi { Yil = "2026-2027", Sezon = Core.Enums.Donem.Bahar }, default);

        Assert.Equal("Acik", olusturulan.Durum);
        Assert.Equal(_kurum.Teknik.Id, _kurum.Db.AkademikDonemler.Single(t => t.Id == olusturulan.Id).FakulteId);
    }

    [Fact]
    public async Task Her_fakulte_var_its_kendi_donemler()
    {
        // Mühendislik'te 2026-2027 Güz zaten var; Teknoloji'de de var. İkisi ayrı kayıt.
        Assert.Single(await Donemler.ListeleAsync(default));
        _kurum.Olarak(_kurum.EngDekani);
        var eng = await Donemler.ListeleAsync(default);

        Assert.Single(eng);
        Assert.Equal(_kurum.EngDonemi.Id, eng[0].Id);
    }

    [Theory]
    [InlineData("2026")]
    [InlineData("2026-2028")]
    [InlineData("2027-2026")]
    [InlineData("abcd-efgh")]
    public async Task Gecersiz_yil_mi_reddedilen(string yil)
    {
        var ex = await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            Donemler.OlusturAsync(new AkademikDonemIstegi { Yil = yil, Sezon = Core.Enums.Donem.Guz }, default));
        Assert.Equal("Yil", ex.Alan);
    }

    [Fact]
    public async Task Ayni_donem_yapamaz_be_acilan_ikiKez_icinde_a_fakulte() =>
        await Assert.ThrowsAsync<CakismaHatasi>(() =>
            Donemler.OlusturAsync(new AkademikDonemIstegi { Yil = "2026-2027", Sezon = Core.Enums.Donem.Guz }, default));

    [Fact]
    public async Task Donem_gider_acik_kapali_yenidenAcilan_kapali_arsivlenen()
    {
        var id = _kurum.TeknikDonemi.Id;

        var kapali = await Donemler.KapatAsync(id, default);
        Assert.Equal("Kapali", kapali.Durum);
        Assert.NotNull(kapali.KapanisZamani);

        Assert.Equal("Acik", (await Donemler.YenidenAcAsync(id, default)).Durum);
        await Donemler.KapatAsync(id, default);

        var arsivlenen = await Donemler.ArsivAsync(id, default);
        Assert.Equal("Arsivlenen", arsivlenen.Durum);
        Assert.NotNull(arsivlenen.ArsivlenmeZamani);
    }

    [Fact]
    public async Task Acik_donem_yapamaz_be_arsivlenen_dogrudan() =>
        await Assert.ThrowsAsync<CakismaHatasi>(() => Donemler.ArsivAsync(_kurum.TeknikDonemi.Id, default));

    [Fact]
    public async Task Arsiv_mi_final()
    {
        var donem = Donem(DonemDurumu.Arsivlenen);

        await Assert.ThrowsAsync<CakismaHatasi>(() => Donemler.YenidenAcAsync(donem.Id, default));
        await Assert.ThrowsAsync<CakismaHatasi>(() => Donemler.KapatAsync(donem.Id, default));
    }

    [Fact]
    public async Task Yalniz_dekan_yonetir_donemler()
    {
        foreach (var kullanici in new[] { _kurum.CsBaskani, _kurum.CsOgretmeni })
        {
            _kurum.Olarak(kullanici);
            await Assert.ThrowsAsync<YasakHatasi>(() => Donemler.KapatAsync(_kurum.TeknikDonemi.Id, default));
            await Assert.ThrowsAsync<YasakHatasi>(() =>
                Donemler.OlusturAsync(new AkademikDonemIstegi { Yil = "2030-2031", Sezon = Core.Enums.Donem.Guz }, default));
        }
    }

    [Fact]
    public async Task Dekan_yapamaz_dokun_baska_fakulte_donem()
    {
        _kurum.Olarak(_kurum.EngDekani);

        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Donemler.KapatAsync(_kurum.TeknikDonemi.Id, default));
        Assert.Equal(DonemDurumu.Acik, _kurum.Db.AkademikDonemler.Single(t => t.Id == _kurum.TeknikDonemi.Id).Durum);
    }

    [Fact]
    public async Task Donem_ile_dersler_yapamaz_be_silinen()
    {
        _kurum.Ders(_kurum.Cs);

        await Assert.ThrowsAsync<CakismaHatasi>(() => Donemler.SilAsync(_kurum.TeknikDonemi.Id, default));
    }

    [Fact]
    public async Task Bos_donem_yetki_be_silinen()
    {
        var donem = Donem(DonemDurumu.Acik);

        await Donemler.SilAsync(donem.Id, default);

        Assert.DoesNotContain(_kurum.Db.AkademikDonemler, t => t.Id == donem.Id);
    }

    // ---------- Kapalı ve arşivdeki dönemde veri değişmez ----------

    [Theory]
    [InlineData(DonemDurumu.Kapali)]
    [InlineData(DonemDurumu.Arsivlenen)]
    public async Task Sinav_ait_kapali_veya_arsivlenen_donem_yapamaz_be_degisen(DonemDurumu durum)
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Cs, Donem(durum), _kurum.CsOgretmeni));
        _kurum.Olarak(_kurum.CsOgretmeni);

        var ex = await Assert.ThrowsAsync<CakismaHatasi>(() => _kurum.Erisim.YonetilebilirGetirAsync(sinav.Id, default));
        Assert.Contains(durum == DonemDurumu.Arsivlenen ? "arşivlendi" : "kapalı", ex.Message);
    }

    [Fact]
    public async Task Kapanis_the_donem_dondurur_sinavlar_but_korur_them_gorunur()
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni));
        _kurum.Olarak(_kurum.CsOgretmeni);
        await _kurum.Erisim.YonetilebilirGetirAsync(sinav.Id, default);

        _kurum.Olarak(_kurum.TeknikDekani);
        await Donemler.KapatAsync(_kurum.TeknikDonemi.Id, default);
        _kurum.Olarak(_kurum.CsOgretmeni);

        await Assert.ThrowsAsync<CakismaHatasi>(() => _kurum.Erisim.YonetilebilirGetirAsync(sinav.Id, default));
        Assert.Equal(sinav.Id, (await _kurum.Erisim.GorunurGetirAsync(sinav.Id, default)).Id);
        Assert.False(await _kurum.Kapsam.YonetYetkisiAsync(sinav.DersId, default));
    }

    [Fact]
    public async Task Ders_yapamaz_be_eklenen_icin_kapali_donem()
    {
        var kapali = Donem(DonemDurumu.Kapali);
        _kurum.Olarak(_kurum.CsBaskani);

        var ex = await Assert.ThrowsAsync<HataliIstekHatasi>(() => _kurum.Dersler.OlusturAsync(new DersIstegi
        {
            Kod = "BM201", Ad = "Yeni", AkademikDonemId = kapali.Id, BolumId = _kurum.Cs.Id
        }, default));
        Assert.Equal(nameof(DersIstegi.AkademikDonemId), ex.Alan);
    }

    [Fact]
    public async Task Ders_yapamaz_kullan_baska_fakulte_donem()
    {
        _kurum.Olarak(_kurum.CsBaskani);

        var ex = await Assert.ThrowsAsync<HataliIstekHatasi>(() => _kurum.Dersler.OlusturAsync(new DersIstegi
        {
            Kod = "BM202", Ad = "Yeni", AkademikDonemId = _kurum.EngDonemi.Id, BolumId = _kurum.Cs.Id
        }, default));
        Assert.Equal(nameof(DersIstegi.AkademikDonemId), ex.Alan);
    }

    [Fact]
    public async Task Agirliklar_ait_kapali_donem_ders_yapamaz_be_degisen()
    {
        var ders = _kurum.Ders(_kurum.Cs, Donem(DonemDurumu.Kapali), _kurum.CsOgretmeni);
        _kurum.Olarak(_kurum.CsOgretmeni);

        await Assert.ThrowsAsync<CakismaHatasi>(() =>
            _kurum.Dersler.VizeAgirligiAyarlaAsync(ders.Id, new DersAgirlikIstegi { VizeAgirligi = 50 }, default));
        Assert.Equal(40, _kurum.Db.Dersler.Single(c => c.Id == ders.Id).VizeAgirligi);
    }

    [Fact]
    public async Task OgretimElemani_atama_mi_engellenen_icinde_kapali_donem()
    {
        var ders = _kurum.Ders(_kurum.Cs, Donem(DonemDurumu.Kapali));
        _kurum.Olarak(_kurum.CsBaskani);

        await Assert.ThrowsAsync<CakismaHatasi>(() => _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.CsOgretmeni.Id, default));
    }
}
