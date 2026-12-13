using System.Text.RegularExpressions;
using Sds.Application.Abstractions;
using Sds.Application.Auth;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>E-posta koduyla ilk giriş ve şifre sıfırlama (§3.6): kod → doğrulama → yeni şifre.</summary>
public class DogrulamaKoduTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Postaci _posta = new();
    private readonly Denetci _denetim = new();

    private sealed class DuzOzetleyici : ISifreOzetleyicisi
    {
        public string Karma(string sifre) => "h:" + sifre;
        public bool Denetle(string sifre, string karma) => karma == "h:" + sifre;
        public string SahteKarma => "h:";
    }

    private sealed class Postaci : IEpostaGonderici
    {
        public List<(string Kime, string Konu, string Govde)> Gonderilen { get; } = [];
        public Task GonderAsync(string kime, string konu, string govde, CancellationToken ct)
        {
            Gonderilen.Add((kime, konu, govde));
            return Task.CompletedTask;
        }
        public string SonKod => Regex.Match(Gonderilen[^1].Govde, @"\b\d{6}\b").Value;
    }

    private sealed class Denetci : IDenetimGunlukYazicisi
    {
        public List<DenetimGirdisi> Kayitlar { get; } = [];
        public Task YazAsync(DenetimGirdisi girdi, CancellationToken ct)
        {
            Kayitlar.Add(girdi);
            return Task.CompletedTask;
        }
    }

    private DogrulamaKoduServisi Servis(params string[] alanlar) => new(_kurum.Db, new DuzOzetleyici(), _posta, _denetim, _kurum.Guncel,
        new DogrulamaKoduSecenekleri { IzinliAlanlar = alanlar.Length == 0 ? ["test.local"] : alanlar });

    private Kullanici SifresizHoca()
    {
        var k = new Kullanici { Eposta = "ilk.hoca@test.local", TamAd = "İlk Hoca", BolumId = _kurum.Cs.Id, SifreKarmasi = "" };
        _kurum.Db.Kullanicilar.Add(k);
        _kurum.Db.SaveChanges();
        return k;
    }

    /// <summary>Kodun oluşturulma zamanını geriye alır (dakika/saat sınırlarını beklemeden denemek için).</summary>
    private void KodlariEskit(TimeSpan sure)
    {
        foreach (var c in _kurum.Db.DogrulamaKodlari)
            c.OlusturmaZamani -= sure;
        _kurum.Db.SaveChanges();
    }

    [Fact]
    public async Task Ilk_giris_kod_dogrula_ve_sifre_belirle()
    {
        var hoca = SifresizHoca();
        var s = Servis();

        Assert.Equal(KodIstekDurumu.Gonderildi, (await s.KodGonderAsync(" Ilk.Hoca@Test.Local ", default)).Durum);
        var ileti = Assert.Single(_posta.Gonderilen);
        Assert.Equal("ilk.hoca@test.local", ileti.Kime);
        Assert.Contains("ilk giriş", ileti.Konu);
        Assert.Contains("10 dakika", ileti.Govde);
        var kayit = Assert.Single(_kurum.Db.DogrulamaKodlari);
        Assert.Equal(DogrulamaAmaci.IlkGiris, kayit.Amac);
        Assert.NotEqual(_posta.SonKod, kayit.KodKarmasi); // kodun kendisi saklanmaz
        Assert.Equal("h:" + _posta.SonKod, kayit.KodKarmasi);

        var dogrulama = await s.DogrulaAsync("ilk.hoca@test.local", _posta.SonKod, default);
        Assert.True(dogrulama.Basarili);
        Assert.True(dogrulama.IlkGiris);
        Assert.NotEqual(dogrulama.Belirtec, kayit.BelirtecKarmasi); // belirteç de özetiyle saklanır

        var damga = hoca.GuvenlikDamgasi;
        var sonuc = await s.SifreBelirleAsync("ilk.hoca@test.local", dogrulama.Belirtec!, "YeniSifre12345.", "YeniSifre12345.", default);
        Assert.Equal(SifreBelirlemeDurumu.Basari, sonuc.Durum);
        Assert.Equal("h:YeniSifre12345.", hoca.SifreKarmasi);
        Assert.NotEqual(damga, hoca.GuvenlikDamgasi);
        Assert.NotNull(kayit.KullanimZamani);

        // Belirteç ve kod bir kez kullanılır.
        Assert.Equal(SifreBelirlemeDurumu.GecersizBelirtec,
            (await s.SifreBelirleAsync("ilk.hoca@test.local", dogrulama.Belirtec!, "BaskaSifre12345.", "BaskaSifre12345.", default)).Durum);
        Assert.False((await s.DogrulaAsync("ilk.hoca@test.local", _posta.SonKod, default)).Basarili);
        Assert.Contains(_denetim.Kayitlar, d => d.Ozet == "İlk giriş: şifre e-posta koduyla belirlendi");
    }

    [Fact]
    public async Task Sifremi_unuttum_ayni_akis()
    {
        var s = Servis();
        await s.KodGonderAsync(_kurum.CsOgretmeni.Eposta, default);
        Assert.Contains("şifre sıfırlama", _posta.Gonderilen[0].Konu);
        var d = await s.DogrulaAsync(_kurum.CsOgretmeni.Eposta, _posta.SonKod, default);
        Assert.False(d.IlkGiris);
        await s.SifreBelirleAsync(_kurum.CsOgretmeni.Eposta, d.Belirtec!, "YeniSifre12345.", "YeniSifre12345.", default);
        Assert.Equal("h:YeniSifre12345.", _kurum.CsOgretmeni.SifreKarmasi);
    }

    [Fact]
    public async Task Kayitsiz_pasif_adres_ayni_yanit_ve_ileti_gitmez()
    {
        var s = Servis();
        _kurum.CsOgretmen2.AktifMi = false;
        _kurum.Db.SaveChanges();

        var kayitsiz = await s.KodGonderAsync("yok@test.local", default);
        var pasif = await s.KodGonderAsync(_kurum.CsOgretmen2.Eposta, default);
        var kayitli = await s.KodGonderAsync(_kurum.CsOgretmeni.Eposta, default);

        Assert.Equal(kayitli, kayitsiz);
        Assert.Equal(kayitli, pasif);
        Assert.Single(_posta.Gonderilen);
        Assert.Contains(_denetim.Kayitlar, d => d.KullaniciEpostasi == "yok@test.local" && d.Ozet!.Contains("gönderilmedi"));
    }

    [Fact]
    public async Task Yalniz_izinli_alan_adi()
    {
        var s = Servis("selcuk.edu.tr");
        var cikti = await s.KodGonderAsync("biri@gmail.com", default);
        Assert.Equal(KodIstekDurumu.GecersizAdres, cikti.Durum);
        Assert.Contains("@selcuk.edu.tr", cikti.Mesaj);
        Assert.Equal(KodIstekDurumu.GecersizAdres, (await s.KodGonderAsync("x@selcuk.edu.tr.kotu.com", default)).Durum);
        Assert.Equal(KodIstekDurumu.GecersizAdres, (await s.KodGonderAsync("Ad <x@selcuk.edu.tr>", default)).Durum);
        Assert.Empty(_posta.Gonderilen);
        Assert.Equal(KodIstekDurumu.Gonderildi, (await s.KodGonderAsync("kimse@selcuk.edu.tr", default)).Durum);
    }

    [Fact]
    public async Task Dakikada_bir_saatte_bes_kod_yeni_kod_eskisini_gecersiz_kilar()
    {
        var s = Servis();
        var e = _kurum.CsOgretmeni.Eposta;

        await s.KodGonderAsync(e, default);
        var ilkKod = _posta.SonKod;
        await s.KodGonderAsync(e, default); // dakika dolmadan: gönderilmez
        Assert.Single(_posta.Gonderilen);

        KodlariEskit(TimeSpan.FromMinutes(2));
        await s.KodGonderAsync(e, default);
        Assert.Equal(2, _posta.Gonderilen.Count);
        if (_posta.SonKod != ilkKod)
            Assert.False((await s.DogrulaAsync(e, ilkKod, default)).Basarili); // eski kod geçersiz

        for (var i = 0; i < 5; i++)
        {
            KodlariEskit(TimeSpan.FromMinutes(2));
            await s.KodGonderAsync(e, default);
        }
        // Son bir saatte en çok 5 kod.
        Assert.Equal(5, _posta.Gonderilen.Count);
        Assert.Contains(_denetim.Kayitlar, d => d.Ozet!.Contains("saatte en çok 5"));
    }

    [Fact]
    public async Task Bes_hatali_denemede_kod_gecersiz_olur()
    {
        var s = Servis();
        var e = _kurum.CsOgretmeni.Eposta;
        await s.KodGonderAsync(e, default);
        var dogru = _posta.SonKod;
        var yanlis = ((int.Parse(dogru) + 1) % 1_000_000).ToString("D6");

        for (var i = 1; i <= 4; i++)
            Assert.Contains($"Kalan deneme: {5 - i}", (await s.DogrulaAsync(e, yanlis, default)).Hata);
        Assert.Contains("Deneme hakkınız doldu", (await s.DogrulaAsync(e, yanlis, default)).Hata);
        Assert.False((await s.DogrulaAsync(e, dogru, default)).Basarili); // doğru kod da artık geçmez
    }

    [Fact]
    public async Task Suresi_dolan_kod_gecmez()
    {
        var s = Servis();
        var e = _kurum.CsOgretmeni.Eposta;
        await s.KodGonderAsync(e, default);
        foreach (var c in _kurum.Db.DogrulamaKodlari)
            c.BitisZamani = DateTime.UtcNow.AddSeconds(-1);
        _kurum.Db.SaveChanges();
        Assert.False((await s.DogrulaAsync(e, _posta.SonKod, default)).Basarili);
    }

    [Fact]
    public async Task Zayif_sifre_reddedilir_belirtec_harcanmaz()
    {
        var s = Servis();
        var e = _kurum.CsOgretmeni.Eposta;
        await s.KodGonderAsync(e, default);
        var d = await s.DogrulaAsync(e, _posta.SonKod, default);

        Assert.Equal(SifreBelirlemeDurumu.PolitikaIhlali, (await s.SifreBelirleAsync(e, d.Belirtec!, "zayif", "zayif", default)).Durum);
        Assert.Equal(SifreBelirlemeDurumu.Uyumsuzluk, (await s.SifreBelirleAsync(e, d.Belirtec!, "YeniSifre12345.", "Baska12345.", default)).Durum);
        Assert.Equal(SifreBelirlemeDurumu.GecersizBelirtec, (await s.SifreBelirleAsync(e, "uydurma", "YeniSifre12345.", "YeniSifre12345.", default)).Durum);
        Assert.Equal(SifreBelirlemeDurumu.GecersizBelirtec, (await s.SifreBelirleAsync(_kurum.CsOgretmen2.Eposta, d.Belirtec!, "YeniSifre12345.", "YeniSifre12345.", default)).Durum);
        Assert.Equal(SifreBelirlemeDurumu.Basari, (await s.SifreBelirleAsync(e, d.Belirtec!, "YeniSifre12345.", "YeniSifre12345.", default)).Durum);
    }

    [Fact]
    public async Task Sifresiz_hesapla_giris_yapilamaz()
    {
        var hoca = SifresizHoca();
        var oturum = new OturumServisi(_kurum.Db, _kurum.Guncel, new DuzOzetleyici(), new SahteBelirtec(), _denetim);
        var cikti = await oturum.GirisAsync(new GirisIstegi { Eposta = hoca.Eposta, Sifre = "" }, default);
        Assert.Equal(GirisDurumu.GecersizKimlikBilgileri, cikti.Durum);
        cikti = await oturum.GirisAsync(new GirisIstegi { Eposta = hoca.Eposta, Sifre = "h:" }, default);
        Assert.Equal(GirisDurumu.GecersizKimlikBilgileri, cikti.Durum);
    }

    [Fact]
    public async Task Oturum_damga_degisince_gecersiz()
    {
        var hoca = _kurum.CsOgretmeni;
        Assert.True(await OturumServisi.OturumGecerliMiAsync(_kurum.Db, hoca.Id, hoca.GuvenlikDamgasi, default));
        Assert.False(await OturumServisi.OturumGecerliMiAsync(_kurum.Db, hoca.Id, "eski", default));
        Assert.False(await OturumServisi.OturumGecerliMiAsync(_kurum.Db, hoca.Id, null, default));
        hoca.AktifMi = false;
        _kurum.Db.SaveChanges();
        Assert.False(await OturumServisi.OturumGecerliMiAsync(_kurum.Db, hoca.Id, hoca.GuvenlikDamgasi, default));
    }

    private sealed class SahteBelirtec : IBelirtecServisi
    {
        public BelirtecSonucu BelirtecOlustur(Kullanici kullanici) => new("t", DateTime.UtcNow.AddHours(1));
    }
}
