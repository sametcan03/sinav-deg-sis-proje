using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Organization;
using Sds.Application.Users;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// Her fakültenin Dekanlığı yalnız kendi fakültesini görür. Kurulum sorumlusu (Seed:AdminEmail) tüm fakülteleri
/// görür ve seçtiği fakültenin Dekanlığı gibi çalışır. Dekanlık, fakültedeki mevcut öğretim elemanına bölüm başkanlığı
/// ya da Dekanlık verebilir ve geri alabilir.
/// </summary>
public class FakulteKapsamTestleri
{
    private readonly TestKurumu _kurum = new();

    private class DuzOzetleyici : ISifreOzetleyicisi
    {
        public string Karma(string sifre) => "h:" + sifre;
        public bool Denetle(string sifre, string karma) => karma == "h:" + sifre;
        public string SahteKarma => "h:";
    }

    private KullaniciServisi Kullanicilar => new(_kurum.Db, new DuzOzetleyici(), _kurum.Guncel, _kurum.Kurum);
    private FakulteServisi Fakulteler => new(_kurum.Db, _kurum.Kurum);
    private BolumServisi Bolumler => new(_kurum.Db, _kurum.Kurum);

    [Fact]
    public async Task Dekan_yalniz_kendi_fakultesini_gorur_secim_cerezi_islemez()
    {
        _kurum.Guncel.SeciliFakulteId = _kurum.Eng.Id; // kurulum sorumlusu değilse yok sayılır

        var liste = await Fakulteler.ListeleAsync(default);

        var tek = Assert.Single(liste);
        Assert.Equal(_kurum.Teknik.Id, tek.Id);
        Assert.True(tek.BenimMi);
        Assert.Equal(_kurum.Teknik.Id, (await _kurum.Kurum.BenAsync(default)).FakulteId);
        await Assert.ThrowsAsync<YasakHatasi>(() => Bolumler.OlusturAsync(new BolumIstegi { FakulteId = _kurum.Eng.Id, Ad = "Yeni" }, default));
    }

    [Fact]
    public async Task Kurulum_sorumlusu_tum_fakulteleri_gorur_ve_sectigini_yonetir()
    {
        _kurum.Guncel.TumFakultelerMi = true;

        var liste = await Fakulteler.ListeleAsync(default);
        Assert.Equal(2, liste.Count);
        Assert.True(liste.Single(f => f.Id == _kurum.Teknik.Id).BenimMi); // seçim yokken kendi fakültesi

        _kurum.Guncel.SeciliFakulteId = _kurum.Eng.Id;
        liste = await Fakulteler.ListeleAsync(default);
        Assert.True(liste.Single(f => f.Id == _kurum.Eng.Id).BenimMi);
        Assert.True(await _kurum.Kurum.DekaniMiAsync(_kurum.Eng.Id, default));
        Assert.False(await _kurum.Kurum.DekaniMiAsync(_kurum.Teknik.Id, default));

        // Seçtiği fakültede bölüm açar ve mevcut öğretim elemanına Dekanlık verir.
        var bolum = await Bolumler.OlusturAsync(new BolumIstegi { FakulteId = _kurum.Eng.Id, Ad = "İnşaat" }, default);
        Assert.Equal(_kurum.Eng.Id, bolum.FakulteId);
        var bulunan = await Kullanicilar.ListeleAsync("hoca.mak", default);
        Assert.Contains(bulunan, u => u.Id == _kurum.BenOgretmeni.Id);
        var dekan = await Kullanicilar.GuncelleAsync(_kurum.BenOgretmeni.Id, new KullaniciGuncellemeIstegi
        {
            TamAd = "hoca.mak", BolumId = _kurum.Ben.Id, AktifMi = true, Roller = ["OgretimElemani", "Dekan"]
        }, default);
        Assert.Contains("Dekan", dekan.Roller);

        // Geçersiz (silinmiş) seçim kendi fakültesine döner.
        _kurum.Guncel.SeciliFakulteId = Guid.NewGuid();
        Assert.Equal(_kurum.Teknik.Id, (await new KurumKapsami(_kurum.Db, _kurum.Guncel).BenAsync(default)).FakulteId);
    }

    [Fact]
    public async Task Dekan_mevcut_ogretim_elemanini_bolum_baskani_yapar_ve_geri_alir()
    {
        // Listede fakültenin bütün hesapları var; öğretim elemanı aranınca da çıkar.
        Assert.Contains(await Kullanicilar.ListeleAsync(null, default), u => u.Id == _kurum.EeOgretmeni.Id);
        Assert.Contains(await Kullanicilar.ListeleAsync("hoca.elk", default), u => u.Id == _kurum.EeOgretmeni.Id);
        // Başka fakültenin öğretim elemanı aranınca da çıkmaz.
        Assert.Empty(await Kullanicilar.ListeleAsync("hoca.mak", default));

        var istek = new KullaniciGuncellemeIstegi { TamAd = "hoca.elk", BolumId = _kurum.Ee.Id, AktifMi = true, Roller = ["OgretimElemani", "BolumBaskani"] };
        var baskan = await Kullanicilar.GuncelleAsync(_kurum.EeOgretmeni.Id, istek, default);
        Assert.Contains("BolumBaskani", baskan.Roller);
        Assert.Contains(await Kullanicilar.ListeleAsync(null, default), u => u.Id == _kurum.EeOgretmeni.Id);

        var geri = await Kullanicilar.GuncelleAsync(_kurum.EeOgretmeni.Id, new KullaniciGuncellemeIstegi
        {
            TamAd = "hoca.elk", BolumId = _kurum.Ee.Id, AktifMi = true, Roller = ["OgretimElemani"]
        }, default);
        Assert.DoesNotContain("BolumBaskani", geri.Roller);

        // Düz öğretim elemanı hesabının diğer bilgileri Bölüm Başkanlığındadır.
        await Assert.ThrowsAsync<YasakHatasi>(() => Kullanicilar.GuncelleAsync(_kurum.EeOgretmeni.Id, new KullaniciGuncellemeIstegi
        {
            TamAd = "Yeni ad", BolumId = _kurum.Ee.Id, AktifMi = true, Roller = ["OgretimElemani"]
        }, default));
    }

    [Fact]
    public async Task Baska_bolum_ve_fakulte_ogretim_elemani_derse_atanir_ve_dersi_gorur()
    {
        var ders = _kurum.Ders(_kurum.Cs);
        _kurum.Olarak(_kurum.CsBaskani);

        var adaylar = await _kurum.Dersler.AtanabilirOgretimElemanlariAsync(ders.Id, default);
        Assert.Equal("Elektrik", adaylar.Single(a => a.Id == _kurum.EeOgretmeni.Id).BolumAdi);
        Assert.Equal("Makine · Mühendislik", adaylar.Single(a => a.Id == _kurum.BenOgretmeni.Id).BolumAdi);

        await _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.EeOgretmeni.Id, default);
        await _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.BenOgretmeni.Id, default, DersRolu.Yardimci);

        foreach (var hoca in new[] { _kurum.EeOgretmeni, _kurum.BenOgretmeni })
        {
            _kurum.Olarak(hoca);
            Assert.Contains(ders.Id, (await _kurum.Kapsam.GorunurDerslerAsync(default)).Select(c => c.Id));
        }
        // Atanmayan başka bölüm hocası görmez.
        _kurum.Olarak(_kurum.CsOgretmen2);
        Assert.DoesNotContain(ders.Id, (await _kurum.Kapsam.GorunurDerslerAsync(default)).Select(c => c.Id));
    }
}
