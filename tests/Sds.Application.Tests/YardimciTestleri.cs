using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Outcomes;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 1.4 Yardımcı öğretim elemanı (yönerge §2; kabul kriteri 2): sorumlu öğretim elemanı yardımcı atar ve kaldırır;
/// yardımcı sınav işlerini yapar, başka yardımcı atayamaz ve ders ayarlarını değiştiremez.
/// </summary>
public class YardimciTestleri
{
    private readonly TestKurumu _kurum = new();

    private class BosCikarici : IBelgeMetinCikaricisi
    {
        public CikarilanBelge Cikar(string dosyaAdi, byte[] veri) => new("", "text/plain");
    }

    private CiktiServisi Ciktilar => new(_kurum.Db, _kurum.Kapsam, new BosCikarici());

    private (Core.Entities.Ders Ders, Core.Entities.Sinav Sinav) SorumluluDers()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        return (ders, _kurum.Sinav(ders));
    }

    [Fact]
    public async Task Sorumlu_atar_yardimci_kim_then_yonetir_sinavlar()
    {
        var (ders, sinav) = SorumluluDers();
        _kurum.Olarak(_kurum.CsOgretmen2);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Erisim.YonetilebilirGetirAsync(sinav.Id, default));

        _kurum.Olarak(_kurum.CsOgretmeni);
        var dto = await _kurum.Dersler.YardimciEkleAsync(ders.Id, _kurum.CsOgretmen2.Id, default);
        Assert.Contains(dto.OgretimElemanlari, i => i.KullaniciId == _kurum.CsOgretmen2.Id && i.Rol == "Yardimci");

        _kurum.Olarak(_kurum.CsOgretmen2);
        Assert.Equal(sinav.Id, (await _kurum.Erisim.YonetilebilirGetirAsync(sinav.Id, default)).Id);
        Assert.True(await _kurum.Kapsam.YonetYetkisiAsync(ders.Id, default));
    }

    [Fact]
    public async Task Yardimci_den_baska_bolum_ait_the_fakulte_mi_izinli_but_degil_den_baska_fakulte()
    {
        var (ders, _) = SorumluluDers();
        _kurum.Olarak(_kurum.CsOgretmeni);

        await _kurum.Dersler.YardimciEkleAsync(ders.Id, _kurum.EeOgretmeni.Id, default);
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => _kurum.Dersler.YardimciEkleAsync(ders.Id, _kurum.BenOgretmeni.Id, default));
    }

    [Fact]
    public async Task Yardimci_yapamaz_ata_baska_yardimci()
    {
        var (ders, _) = SorumluluDers();
        _kurum.Yardimci(ders, _kurum.CsOgretmen2);
        _kurum.Olarak(_kurum.CsOgretmen2);

        await Assert.ThrowsAsync<YasakHatasi>(() => _kurum.Dersler.YardimciEkleAsync(ders.Id, _kurum.EeOgretmeni.Id, default));
        Assert.Empty(await _kurum.Dersler.AtanabilirOgretimElemanlariAsync(ders.Id, default));
    }

    [Fact]
    public async Task Yardimci_yapamaz_degisiklik_ders_ayarlar()
    {
        var (ders, _) = SorumluluDers();
        _kurum.Yardimci(ders, _kurum.CsOgretmen2);
        _kurum.Olarak(_kurum.CsOgretmen2);

        await Assert.ThrowsAsync<YasakHatasi>(() =>
            _kurum.Dersler.VizeAgirligiAyarlaAsync(ders.Id, new DersAgirlikIstegi { VizeAgirligi = 30 }, default));
        await Assert.ThrowsAsync<YasakHatasi>(() =>
            Ciktilar.OlusturAsync(ders.Id, new OgrenmeCiktiIstegi { Aciklama = "Yeni çıktı" }, default));

        _kurum.Olarak(_kurum.CsOgretmeni);
        await _kurum.Dersler.VizeAgirligiAyarlaAsync(ders.Id, new DersAgirlikIstegi { VizeAgirligi = 30 }, default);
        await Ciktilar.OlusturAsync(ders.Id, new OgrenmeCiktiIstegi { Aciklama = "Yeni çıktı" }, default);
    }

    [Fact]
    public async Task Kaldirma_yardimci_iptalEder_erisim()
    {
        var (ders, sinav) = SorumluluDers();
        _kurum.Yardimci(ders, _kurum.CsOgretmen2);

        _kurum.Olarak(_kurum.CsOgretmeni);
        await _kurum.Dersler.YardimciKaldirAsync(ders.Id, _kurum.CsOgretmen2.Id, default);

        _kurum.Olarak(_kurum.CsOgretmen2);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Erisim.GorunurGetirAsync(sinav.Id, default));
    }

    [Fact]
    public async Task Sorumlu_yapamaz_kaldir_baska_sorumlu_but_baskan_yetki()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni, _kurum.CsOgretmen2);
        _kurum.Olarak(_kurum.CsOgretmeni);

        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Dersler.YardimciKaldirAsync(ders.Id, _kurum.CsOgretmen2.Id, default));
        await Assert.ThrowsAsync<YasakHatasi>(() => _kurum.Dersler.OgretimElemaniKaldirAsync(ders.Id, _kurum.CsOgretmen2.Id, default));

        _kurum.Olarak(_kurum.CsBaskani);
        await _kurum.Dersler.OgretimElemaniKaldirAsync(ders.Id, _kurum.CsOgretmen2.Id, default);
    }

    [Fact]
    public async Task Baskan_atar_ile_rol_ve_kaldirir_yardimci()
    {
        var ders = _kurum.Ders(_kurum.Cs);
        _kurum.Olarak(_kurum.CsBaskani);

        await _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.CsOgretmeni.Id, default);
        var dto = await _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.CsOgretmen2.Id, default, DersRolu.Yardimci);
        Assert.Equal("Sorumlu", dto.OgretimElemanlari.Single(i => i.KullaniciId == _kurum.CsOgretmeni.Id).Rol);
        Assert.Equal("Yardimci", dto.OgretimElemanlari.Single(i => i.KullaniciId == _kurum.CsOgretmen2.Id).Rol);

        dto = await _kurum.Dersler.YardimciKaldirAsync(ders.Id, _kurum.CsOgretmen2.Id, default);
        Assert.DoesNotContain(dto.OgretimElemanlari, i => i.KullaniciId == _kurum.CsOgretmen2.Id);
    }

    [Fact]
    public async Task Diger_ogretimElemani_yapamaz_ata_yardimcilar()
    {
        var (ders, _) = SorumluluDers();
        _kurum.Olarak(_kurum.EeOgretmeni);

        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Dersler.YardimciEkleAsync(ders.Id, _kurum.EeOgretmeni.Id, default));
    }

    [Fact]
    public async Task Yardimci_atama_mi_engellenen_icinde_kapali_donem()
    {
        var donem = new Core.Entities.AkademikDonem { FakulteId = _kurum.Teknik.Id, Yil = "2025-2026", Sezon = Donem.Bahar, Durum = DonemDurumu.Kapali };
        _kurum.Db.AkademikDonemler.Add(donem);
        _kurum.Db.SaveChanges();
        var ders = _kurum.Ders(_kurum.Cs, donem, _kurum.CsOgretmeni);
        _kurum.Olarak(_kurum.CsOgretmeni);

        await Assert.ThrowsAsync<CakismaHatasi>(() => _kurum.Dersler.YardimciEkleAsync(ders.Id, _kurum.CsOgretmen2.Id, default));
    }
}

/// <summary>3.1 Sınav bileşenleri.</summary>
public class SinavBilesenTestleri
{
    [Theory]
    [InlineData(SinavTuru.Proje)]
    [InlineData(SinavTuru.Odev)]
    [InlineData(SinavTuru.Uygulama)]
    [InlineData(SinavTuru.KisaSinav)]
    public void Diger_bilesenler_are_degil_engellenen_ile_sinav_sira(SinavTuru tur) =>
        Assert.Null(Exams.SinavServisi.SiraEngeli(tur, []));

    [Fact]
    public void Final_hala_gerektirir_vize() =>
        Assert.NotNull(Exams.SinavServisi.SiraEngeli(SinavTuru.Final, []));
}
