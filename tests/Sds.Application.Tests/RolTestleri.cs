using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Organization;
using Sds.Application.Users;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 1.3 Rol düzeni (yönerge §2): Dekanlık Yönetimi fakültesinde, Bölüm Başkanlığı bölümünde, öğretim elemanı
/// atandığı derste yetkilidir. Kabul kriteri 1: öğretim elemanı başkasının dersine, bölüm başkanı başka bölüme erişemez.
/// </summary>
public class RolTestleri
{
    private readonly TestKurumu _kurum = new();

    private class DuzOzetleyici : ISifreOzetleyicisi
    {
        public string Karma(string sifre) => "h:" + sifre;
        public bool Denetle(string sifre, string karma) => karma == "h:" + sifre;
        public string SahteKarma => "h:";
    }

    private KullaniciServisi Kullanicilar => new(_kurum.Db, new DuzOzetleyici(), _kurum.Guncel, _kurum.Kurum);
    private BolumServisi Bolumler => new(_kurum.Db, _kurum.Kurum);

    private async Task<List<Guid>> GorunurAsync() =>
        (await _kurum.Kapsam.GorunurDerslerAsync(default)).Select(c => c.Id).ToList();

    // ---------- Görme kapsamı (kabul kriteri 1) ----------

    [Fact]
    public async Task Her_rol_gorur_yalniz_its_kapsam()
    {
        var csBenim = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        var csDiger = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmen2);
        var ee = _kurum.Ders(_kurum.Ee, null, _kurum.EeOgretmeni);
        var me = _kurum.Ders(_kurum.Ben, null, _kurum.BenOgretmeni);

        _kurum.Olarak(_kurum.CsOgretmeni);
        Assert.Equal([csBenim.Id], await GorunurAsync());

        // Bölüm başkanı içeriği yalnız Bölüm Başkanlığına gönderilmiş derste görür (yönerge §11); tanımı hepsinde.
        _kurum.Olarak(_kurum.CsBaskani);
        Assert.Empty(await GorunurAsync());
        Assert.Equal(new[] { csBenim.Id, csDiger.Id }.Order(), (await _kurum.Kapsam.TanimliDerslerAsync(default)).Select(c => c.Id).ToList().Order());
        _kurum.Olarak(_kurum.CsOgretmeni);
        Assert.Equal("Gonderildi", (await _kurum.Dersler.RaporuGonderAsync(csBenim.Id, default)).RaporDurumu);
        await Assert.ThrowsAsync<CakismaHatasi>(() => _kurum.Dersler.RaporuGonderAsync(csBenim.Id, default)); // iki kez gönderilmez
        _kurum.Olarak(_kurum.CsBaskani);
        Assert.Equal([csBenim.Id], await GorunurAsync());
        _kurum.Olarak(_kurum.CsOgretmen2); // başkasının dersini gönderemez
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Dersler.RaporuGonderAsync(csBenim.Id, default));
        _kurum.Olarak(_kurum.CsBaskani); // bölüm başkanı kendisi gönderemez, gönderilmemişte revizyon isteyemez
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Dersler.RaporuGonderAsync(csDiger.Id, default));
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Dersler.RevizyonIsteAsync(csDiger.Id, "eksik", default));
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => _kurum.Dersler.RevizyonIsteAsync(csBenim.Id, " ", default));

        // Revizyon istenince rapor öğretim elemanına döner, bölüm başkanı yeniden gönderilene kadar göremez.
        var donen = await _kurum.Dersler.RevizyonIsteAsync(csBenim.Id, "Final analizini tamamlayın", default);
        Assert.Equal(("RevizyonIstendi", "Final analizini tamamlayın"), (donen.RaporDurumu, donen.RevizyonNotu));
        Assert.Empty(await GorunurAsync());
        _kurum.Olarak(_kurum.CsOgretmeni);
        await _kurum.Dersler.RaporuGonderAsync(csBenim.Id, default);
        _kurum.Olarak(_kurum.CsBaskani);
        Assert.Equal([csBenim.Id], await GorunurAsync());
        _kurum.Olarak(_kurum.CsOgretmeni); // geri çekince yeniden taslak
        Assert.Equal("Taslak", (await _kurum.Dersler.RaporuGeriCekAsync(csBenim.Id, default)).RaporDurumu);
        _kurum.Olarak(_kurum.CsBaskani);
        Assert.Empty(await GorunurAsync());

        // Dekanlık ders görmez (yalnız özet raporlar).
        _kurum.Olarak(_kurum.TeknikDekani);
        Assert.Empty(await GorunurAsync());
    }

    [Fact]
    public async Task OgretimElemani_yapamaz_ulas_baska_ogretimElemanlari_sinav()
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmen2));
        _kurum.Olarak(_kurum.CsOgretmeni);

        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Erisim.GorunurGetirAsync(sinav.Id, default));
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Erisim.YonetilebilirGetirAsync(sinav.Id, default));
    }

    [Fact]
    public async Task Bolum_baskan_yapamaz_ulas_baska_bolum()
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Ee, null, _kurum.EeOgretmeni));
        _kurum.Olarak(_kurum.CsBaskani);

        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Erisim.GorunurGetirAsync(sinav.Id, default));
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Dersler.GetirAsync(sinav.DersId, default));
    }

    [Fact]
    public async Task Baskan_gorur_sinavlar_dekan_gormez_yalniz_atanan_ogretimElemani_degistirir()
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni));

        _kurum.Olarak(_kurum.CsBaskani);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Erisim.GorunurGetirAsync(sinav.Id, default)); // izin yok
        _kurum.Olarak(_kurum.CsOgretmeni);
        await _kurum.Dersler.RaporuGonderAsync(sinav.DersId, default);
        _kurum.Olarak(_kurum.CsBaskani);
        Assert.Equal(sinav.Id, (await _kurum.Erisim.GorunurGetirAsync(sinav.Id, default)).Id);
        await Assert.ThrowsAsync<YasakHatasi>(() => _kurum.Erisim.YonetilebilirGetirAsync(sinav.Id, default));

        _kurum.Olarak(_kurum.TeknikDekani);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Erisim.GorunurGetirAsync(sinav.Id, default));

        _kurum.Olarak(_kurum.CsOgretmeni);
        Assert.Equal(sinav.Id, (await _kurum.Erisim.YonetilebilirGetirAsync(sinav.Id, default)).Id);
    }

    [Fact]
    public async Task Yalniz_fakulte_dekan_kilidiAcar_sinavlar()
    {
        var sinav = _kurum.Sinav(_kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni));

        _kurum.Olarak(_kurum.CsOgretmeni);
        await Assert.ThrowsAsync<YasakHatasi>(() => _kurum.Erisim.DekanIcinGetirAsync(sinav.Id, default));
        _kurum.Olarak(_kurum.EngDekani);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Erisim.DekanIcinGetirAsync(sinav.Id, default));
        _kurum.Olarak(_kurum.TeknikDekani);
        Assert.Equal(sinav.Id, (await _kurum.Erisim.DekanIcinGetirAsync(sinav.Id, default)).Id);
    }

    // ---------- Ders tanımlama: Bölüm Başkanlığı ----------

    private DersIstegi YeniDers(Bolum d) => new()
    {
        Kod = "BM" + Random.Shared.Next(100, 999), Ad = "Yeni ders", BolumId = d.Id,
        AkademikDonemId = (d.FakulteId == _kurum.Teknik.Id ? _kurum.TeknikDonemi : _kurum.EngDonemi).Id
    };

    [Fact]
    public async Task Baskan_tanimlar_dersler_yalniz_icinde_kendi_bolum()
    {
        _kurum.Olarak(_kurum.CsBaskani);
        var olusturulan = await _kurum.Dersler.OlusturAsync(YeniDers(_kurum.Cs), default);
        Assert.Equal(_kurum.Cs.Id, olusturulan.BolumId);

        await Assert.ThrowsAsync<YasakHatasi>(() => _kurum.Dersler.OlusturAsync(YeniDers(_kurum.Ee), default));
    }

    [Fact]
    public async Task Dekan_ve_ogretimElemani_yap_degil_tanimla_dersler()
    {
        foreach (var kullanici in new[] { _kurum.TeknikDekani, _kurum.CsOgretmeni })
        {
            _kurum.Olarak(kullanici);
            await Assert.ThrowsAsync<YasakHatasi>(() => _kurum.Dersler.OlusturAsync(YeniDers(_kurum.Cs), default));
        }
    }

    [Fact]
    public async Task Baskan_yapamaz_tasi_ders_icin_baska_bolum()
    {
        var ders = _kurum.Ders(_kurum.Cs);
        _kurum.Olarak(_kurum.CsBaskani);
        var istek = YeniDers(_kurum.Ee);

        await Assert.ThrowsAsync<YasakHatasi>(() => _kurum.Dersler.GuncelleAsync(ders.Id, istek, default));
    }

    [Fact]
    public async Task Baskan_atar_ogretimElemanlari_baska_fakulteden_de()
    {
        var ders = _kurum.Ders(_kurum.Cs);
        _kurum.Olarak(_kurum.CsBaskani);

        await _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.CsOgretmeni.Id, default);
        await _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.EeOgretmeni.Id, default);
        await Assert.ThrowsAsync<CakismaHatasi>(() => _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.CsOgretmeni.Id, default));

        // Başka fakültedeki öğretim elemanı aday listesinde bölüm · fakülte adıyla, kendi fakültesindekilerden sonra çıkar.
        var adaylar = await _kurum.Dersler.AtanabilirOgretimElemanlariAsync(ders.Id, default);
        Assert.DoesNotContain(adaylar, c => c.Id == _kurum.CsOgretmeni.Id);
        Assert.Contains(adaylar, c => c.Id == _kurum.CsOgretmen2.Id);
        var baska = Assert.Single(adaylar, c => c.Id == _kurum.BenOgretmeni.Id);
        Assert.Contains(" · ", baska.BolumAdi);
        Assert.True(adaylar.FindIndex(c => c.Id == _kurum.CsOgretmen2.Id) < adaylar.FindIndex(c => c.Id == _kurum.BenOgretmeni.Id));

        // Aynı hesapla başka fakültenin dersi: atanır ve öğretim elemanı dersi görür.
        await _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.BenOgretmeni.Id, default);
        _kurum.Olarak(_kurum.BenOgretmeni);
        Assert.Contains(ders.Id, (await _kurum.Kapsam.GorunurDerslerAsync(default)).Select(c => c.Id).ToList());
        _kurum.Olarak(_kurum.CsBaskani);

        await _kurum.Dersler.OgretimElemaniKaldirAsync(ders.Id, _kurum.EeOgretmeni.Id, default);
        await _kurum.Dersler.OgretimElemaniKaldirAsync(ders.Id, _kurum.BenOgretmeni.Id, default);
        Assert.Single(_kurum.Db.DersOgretimElemanlari.Where(ci => ci.DersId == ders.Id));
    }

    [Fact]
    public async Task Diger_baskan_yapamaz_ata_ogretimElemanlari()
    {
        var ders = _kurum.Ders(_kurum.Cs);
        _kurum.Olarak(_kurum.EeBaskani);

        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Dersler.OgretimElemaniEkleAsync(ders.Id, _kurum.EeOgretmeni.Id, default));
        Assert.Empty(await _kurum.Dersler.AtanabilirOgretimElemanlariAsync(ders.Id, default));
    }

    // ---------- Hesaplar ----------

    private static KullaniciOlusturmaIstegi YeniKullanici(Bolum d, params KullaniciRolleri[] roller) => new()
    {
        Eposta = $"yeni{Guid.NewGuid():N}@test.local", TamAd = "Yeni", BolumId = d.Id,
        Roller = roller.Select(r => r.ToString()).ToArray()
    };

    [Fact]
    public async Task Dekan_olusturur_hesaplar_ve_atar_bolum_baskanlar_icinde_kendi_fakulte()
    {
        var baskan = await Kullanicilar.OlusturAsync(YeniKullanici(_kurum.Ee, KullaniciRolleri.OgretimElemani, KullaniciRolleri.BolumBaskani), default);
        Assert.Contains("BolumBaskani", baskan.Kullanici.Roller);
        // Hesap şifresiz açılır; kişi ilk girişte e-posta koduyla şifresini belirler.
        var kayit = _kurum.Db.Kullanicilar.Single(u => u.Id == baskan.Kullanici.Id);
        Assert.Equal("", kayit.SifreKarmasi);
        Assert.False(kayit.SifreDegistirmesiGerekir);

        await Assert.ThrowsAsync<YasakHatasi>(() => Kullanicilar.OlusturAsync(YeniKullanici(_kurum.Ben, KullaniciRolleri.OgretimElemani), default));
    }

    [Fact]
    public async Task Baskan_olusturur_yalniz_ogretimElemanlari_icinde_kendi_bolum()
    {
        _kurum.Olarak(_kurum.CsBaskani);

        await Kullanicilar.OlusturAsync(YeniKullanici(_kurum.Cs, KullaniciRolleri.OgretimElemani), default);
        await Assert.ThrowsAsync<YasakHatasi>(() => Kullanicilar.OlusturAsync(YeniKullanici(_kurum.Cs, KullaniciRolleri.BolumBaskani), default));
        await Assert.ThrowsAsync<YasakHatasi>(() => Kullanicilar.OlusturAsync(YeniKullanici(_kurum.Cs, KullaniciRolleri.Dekan), default));
        await Assert.ThrowsAsync<YasakHatasi>(() => Kullanicilar.OlusturAsync(YeniKullanici(_kurum.Ee, KullaniciRolleri.OgretimElemani), default));
    }

    [Fact]
    public async Task Baskan_listeler_ve_sifirlar_yalniz_ogretimElemani_hesaplar_ait_kendi_bolum()
    {
        _kurum.Olarak(_kurum.CsBaskani);

        var listelenen = (await Kullanicilar.ListeleAsync(null, default)).Select(u => u.Id).ToList();
        Assert.Equal(new[] { _kurum.CsOgretmeni.Id, _kurum.CsOgretmen2.Id }.Order(), listelenen.Order());

        var damga = _kurum.CsOgretmeni.GuvenlikDamgasi;
        await Kullanicilar.SifreIptalEtAsync(_kurum.CsOgretmeni.Id, default);
        Assert.Equal("", _kurum.CsOgretmeni.SifreKarmasi);
        Assert.NotEqual(damga, _kurum.CsOgretmeni.GuvenlikDamgasi); // açık oturumlar kapanır
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Kullanicilar.SifreIptalEtAsync(_kurum.TeknikDekani.Id, default));
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Kullanicilar.SifreIptalEtAsync(_kurum.EeOgretmeni.Id, default));
    }

    [Fact]
    public async Task Baskan_yapamaz_yukselt_an_ogretimElemani()
    {
        _kurum.Olarak(_kurum.CsBaskani);

        await Assert.ThrowsAsync<YasakHatasi>(() => Kullanicilar.GuncelleAsync(_kurum.CsOgretmeni.Id, new KullaniciGuncellemeIstegi
        {
            TamAd = "x", BolumId = _kurum.Cs.Id, AktifMi = true, Roller = ["OgretimElemani", "BolumBaskani"]
        }, default));
    }

    [Fact]
    public async Task Dekan_sayfasi_bolume_gore_suzer()
    {
        var hepsi = await Kullanicilar.SayfaAsync(null, null, 1, default);
        Assert.Contains(hepsi.Bolumler, b => b.Id == _kurum.Cs.Id);
        Assert.DoesNotContain(hepsi.Bolumler, b => b.Id == _kurum.Ben.Id);
        var cs = await Kullanicilar.SayfaAsync(null, _kurum.Cs.Id, 1, default);
        Assert.NotEmpty(cs.Kullanicilar);
        Assert.All(cs.Kullanicilar, u => Assert.Equal(_kurum.Cs.Id, u.BolumId));
        Assert.Equal(cs.Kullanicilar.Count, cs.Toplam);
        Assert.Equal(1, (await Kullanicilar.SayfaAsync(null, null, 99, default)).Sayfa); // taşan sayfa sona çekilir
    }

    [Fact]
    public async Task Dekan_listeler_fakultesindeki_butun_hesaplari()
    {
        var listelenen = (await Kullanicilar.ListeleAsync(null, default)).Select(u => u.Id).ToHashSet();

        Assert.Contains(_kurum.EeBaskani.Id, listelenen);
        // Dekanlık fakültedeki öğretim elemanlarını da görür; başka fakülteyi görmez.
        Assert.Contains(_kurum.CsOgretmeni.Id, listelenen);
        Assert.DoesNotContain(_kurum.BenOgretmeni.Id, listelenen);
        Assert.DoesNotContain(_kurum.EngDekani.Id, listelenen);
    }

    [Fact]
    public async Task Son_dekan_ait_fakulte_yapamaz_kaybet_the_rol()
    {
        _kurum.Olarak(_kurum.EngDekani);
        var kendi = new KullaniciGuncellemeIstegi { TamAd = "x", BolumId = _kurum.Ben.Id, AktifMi = true, Roller = ["BolumBaskani"] };

        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Kullanicilar.GuncelleAsync(_kurum.EngDekani.Id, kendi, default));
    }

    [Fact]
    public async Task OgretimElemani_yapamaz_yonet_hesaplar()
    {
        _kurum.Olarak(_kurum.CsOgretmeni);

        await Assert.ThrowsAsync<YasakHatasi>(() => Kullanicilar.ListeleAsync(null, default));
    }

    // ---------- Bölümler ve fakülte ----------

    [Fact]
    public async Task Dekan_tanimlar_bolumler_yalniz_icinde_kendi_fakulte()
    {
        var olusturulan = await Bolumler.OlusturAsync(new BolumIstegi { FakulteId = _kurum.Teknik.Id, Ad = "Mekatronik" }, default);
        Assert.Equal(_kurum.Teknik.Id, olusturulan.FakulteId);

        await Assert.ThrowsAsync<YasakHatasi>(() =>
            Bolumler.OlusturAsync(new BolumIstegi { FakulteId = _kurum.Eng.Id, Ad = "Kimya" }, default));

        _kurum.Olarak(_kurum.CsBaskani);
        await Assert.ThrowsAsync<YasakHatasi>(() =>
            Bolumler.OlusturAsync(new BolumIstegi { FakulteId = _kurum.Teknik.Id, Ad = "Yazılım" }, default));
    }

    [Fact]
    public async Task Dekan_yenidenAdlandirir_yalniz_kendi_fakulte()
    {
        var fakulteler = new FakulteServisi(_kurum.Db, _kurum.Kurum);

        await fakulteler.GuncelleAsync(_kurum.Teknik.Id, new FakulteIstegi { Ad = "Teknoloji Fakültesi" }, default);
        await Assert.ThrowsAsync<YasakHatasi>(() =>
            fakulteler.GuncelleAsync(_kurum.Eng.Id, new FakulteIstegi { Ad = "x" }, default));
        // Dekanlık listede yalnız kendi fakültesini görür (diğer fakülteler kurulum sorumlusuna açıktır).
        var listeleme = await fakulteler.ListeleAsync(default);
        Assert.Equal([_kurum.Teknik.Id], listeleme.Where(f => f.BenimMi).Select(f => f.Id));
        Assert.DoesNotContain(listeleme, f => f.Id == _kurum.Eng.Id);
    }

    [Fact]
    public void Kaldirilan_roller_are_reddedilen()
    {
        Assert.False(Enum.TryParse<KullaniciRolleri>("Admin", out _));
        Assert.False(Enum.TryParse<KullaniciRolleri>("Rector", out _));
    }
}
