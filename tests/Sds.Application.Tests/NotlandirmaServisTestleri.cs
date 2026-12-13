using Microsoft.EntityFrameworkCore;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;

namespace Sds.Application.Tests;

/// <summary>Optik kayıtların puanlanması; veritabanı yerine bellek içi EF Core sağlayıcısı kullanılır.</summary>
public class NotlandirmaServisTestleri
{
    private readonly UygulamaDbBaglami _db = new(new DbContextOptionsBuilder<UygulamaDbBaglami>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);

    private readonly Sinav _sinav;

    public NotlandirmaServisTestleri()
    {
        var ders = new Ders { Kod = "BM101", Ad = "Test" };
        _sinav = new Sinav { DersId = ders.Id, Ad = "Vize", EnFazlaPuan = 100, SoruSayisi = 4, KitapcikSayisi = 1 };
        _db.Dersler.Add(ders);
        _db.Sinavlar.Add(_sinav);
    }

    private void Sorular(params decimal[] skorlar)
    {
        for (var i = 0; i < skorlar.Length; i++)
            _db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = i + 1, EnFazlaSkorlar = skorlar[i] });
        _sinav.SoruSayisi = skorlar.Length;
    }

    private void Anahtar(string kitapcik, string[] dogru, int[]? sira = null)
    {
        var anahtar = new CevapAnahtari { SinavId = _sinav.Id, Kitapcik = kitapcik };
        for (var i = 0; i < dogru.Length; i++)
            anahtar.Ogeler.Add(new CevapAnahtarOgesi { CevapAnahtarId = anahtar.Id, Konum = i + 1, DogruSecenekler = dogru[i] });
        _db.CevapAnahtarlari.Add(anahtar);
        if (sira is null)
            return;
        for (var i = 0; i < sira.Length; i++)
            _db.KitapcikSoruHaritalari.Add(new KitapcikSoruHaritasi
                { SinavId = _sinav.Id, Kitapcik = kitapcik, Konum = i + 1, SoruNumarasi = sira[i] });
    }

    private Ogrenci Sayfa(string? kitapcik, string cevaplar, EslestirmeDurumu durum = EslestirmeDurumu.OtomatikEslesen, bool listedeMi = true)
    {
        var ogrenci = new Ogrenci { OgrenciNo = Guid.NewGuid().ToString("N")[..9], TamAd = "Öğrenci" };
        _db.Ogrenciler.Add(ogrenci);
        _db.OptikKayitlar.Add(new OptikKayit
        {
            SinavId = _sinav.Id, SatirNumarasi = _db.ChangeTracker.Entries<OptikKayit>().Count() + 1,
            Kitapcik = kitapcik, HamCevaplar = cevaplar, EslestirmeDurumu = durum, OnerilenOgrenciId = ogrenci.Id
        });
        if (listedeMi)
            _db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = _sinav.Id, OgrenciId = ogrenci.Id });
        return ogrenci;
    }

    private Ogrenci ListedeDevamsiz()
    {
        var ogrenci = new Ogrenci { OgrenciNo = "000000001", TamAd = "Gelmeyen" };
        _db.Ogrenciler.Add(ogrenci);
        _db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = _sinav.Id, OgrenciId = ogrenci.Id });
        return ogrenci;
    }

    private async Task<NotlandirmaOzetDto> NotAsync()
    {
        await _db.SaveChangesAsync();
        return await new NotlandirmaServisi(_db).NotAsync(_sinav, CancellationToken.None);
    }

    private SinavSonucu SonucuGetir(Ogrenci s) =>
        _db.SinavSonuclari.Include(r => r.Cevaplar).ThenInclude(a => a.SinavSorusu).Single(r => r.OgrenciId == s.Id);

    [Fact]
    public async Task Dogru_cevaplar_kazan_esit_paylar_ait_enFazla_puan()
    {
        Sorular(0, 0, 0, 0);
        Anahtar("A", ["A", "B", "C", "D"]);
        var tum = Sayfa("A", "ABCD");
        var yarim = Sayfa("A", "AB-E");

        await NotAsync();

        Assert.Equal(100m, SonucuGetir(tum).HamPuan);
        Assert.Equal(50m, SonucuGetir(yarim).HamPuan);
    }

    [Fact]
    public async Task Kitapcik_B_mi_puanlanan_karsi_its_kendi_sira_ve_kaydedilen_ile_soru_numara()
    {
        Sorular(0, 0, 0, 0);
        _sinav.KitapcikSayisi = 2;
        Anahtar("A", ["A", "B", "C", "D"]);
        // B kitapçığının 1. sırası asıl 3. soru, 2. sırası 1. soru... Şıklar yerinde kalır.
        Anahtar("B", ["C", "A", "D", "B"], [3, 1, 4, 2]);
        var a = Sayfa("A", "ABCD");
        var b = Sayfa("B", "CADB");
        var anahtarliB = Sayfa("B", "ABCD");

        await NotAsync();

        Assert.Equal(100m, SonucuGetir(a).HamPuan);
        Assert.Equal(100m, SonucuGetir(b).HamPuan);
        Assert.Equal(0m, SonucuGetir(anahtarliB).HamPuan);
        var cevaplar = SonucuGetir(b).Cevaplar.ToDictionary(x => x.SinavSorusu.Numara, x => x.VerilenSecenek);
        Assert.Equal("A", cevaplar[1]);
        Assert.Equal("C", cevaplar[3]);
        Assert.Equal("B", SonucuGetir(b).Kitapcik);
    }

    [Fact]
    public async Task Bos_coklu_ve_gecersiz_isaretler_puan_sifir()
    {
        Sorular(0, 0, 0, 0);
        Anahtar("A", ["A", "B", "C", "D"]);
        var s = Sayfa("A", "A-*?");

        await NotAsync();

        var r = SonucuGetir(s);
        Assert.Equal(25m, r.HamPuan);
        var verilen = r.Cevaplar.ToDictionary(x => x.SinavSorusu.Numara, x => x.VerilenSecenek);
        Assert.Null(verilen[2]);
        Assert.Equal(NotlandirmaServisi.CokluIsaretleme, verilen[3]);
        Assert.Equal(NotlandirmaServisi.GecersizIsaretleme, verilen[4]);
    }

    [Fact]
    public async Task Herhangi_ait_coklu_dogru_secenekler_mi_kabulEdilen()
    {
        Sorular(0, 0);
        Anahtar("A", ["AB", "C"]);
        var ilk = Sayfa("A", "AC");
        var ikinci = Sayfa("A", "BC");
        var ikisi = Sayfa("A", "*C");

        await NotAsync();

        Assert.Equal(100m, SonucuGetir(ilk).HamPuan);
        Assert.Equal(100m, SonucuGetir(ikinci).HamPuan);
        Assert.Equal(50m, SonucuGetir(ikisi).HamPuan); // çift işaret yanlış sayılır
    }

    [Fact]
    public async Task Iptal_soru_ile_dinamik_skorlar_mi_paylasilan_ile_the_kalan()
    {
        Sorular(0, 0, 0, 0);
        Anahtar("A", ["A", "", "C", "D"]);
        var s = Sayfa("A", "AXCD");

        var ozet = await NotAsync();

        Assert.Equal([2], ozet.IptalSorular);
        Assert.Equal(100m, SonucuGetir(s).HamPuan); // 3 × 33,33…
    }

    [Fact]
    public async Task Iptal_soru_ile_sabit_skorlar_mi_verilen_icin_herkes()
    {
        _sinav.SkorlarDagitmaDinamik = false;
        Sorular(10, 20, 30, 40);
        Anahtar("A", ["A", "", "C", "D"]);
        var bos = Sayfa("A", "----");

        await NotAsync();

        Assert.Equal(20m, SonucuGetir(bos).HamPuan);
    }

    [Fact]
    public async Task Eslesmeyen_kayitlar_are_degil_notlanan_ve_liste_ogrenciler_are_devamsiz()
    {
        Sorular(0, 0);
        Anahtar("A", ["A", "B"]);
        var eslesmeyen = Sayfa("A", "AB", EslestirmeDurumu.OnerilenEslestirme);
        var devamsiz = ListedeDevamsiz();

        await NotAsync();

        var u = SonucuGetir(eslesmeyen);
        Assert.Equal(KatilimDurumu.Devamsiz, u.Katilim);
        Assert.Null(u.HamPuan);
        Assert.Equal(KatilimDurumu.Devamsiz, SonucuGetir(devamsiz).Katilim);
    }

    [Fact]
    public async Task Eksik_kitapcik_anahtar_birakir_sayfa_notlanmamis_ile_uyari()
    {
        Sorular(0, 0);
        _sinav.KitapcikSayisi = 2;
        Anahtar("A", ["A", "B"]);
        var s = Sayfa("B", "AB");

        var ozet = await NotAsync();

        Assert.Equal(1, ozet.AtlananSayi);
        Assert.Contains(ozet.Uyarilar, w => w.Contains("B kitapçığının"));
        var r = SonucuGetir(s);
        Assert.Equal(KatilimDurumu.Katildi, r.Katilim);
        Assert.Null(r.HamPuan);
    }

    [Fact]
    public async Task Duzeltmeler_are_eklenen_ve_sinirlanan_icin_enFazla_puan()
    {
        Sorular(0, 0);
        Anahtar("A", ["A", "B"]);
        var ust = Sayfa("A", "AB");
        var dusuk = Sayfa("A", "--");
        await NotAsync();

        _db.PuanDuzeltmeleri.Add(new PuanDuzeltmesi { SinavSonucId = SonucuGetir(ust).Id, Miktar = 10, Gerekce = "bonus" });
        _db.PuanDuzeltmeleri.Add(new PuanDuzeltmesi { SinavSonucId = SonucuGetir(dusuk).Id, Miktar = 10, Gerekce = "bonus" });
        await _db.SaveChangesAsync();
        await new NotlandirmaServisi(_db).FinalPuanlariYenidenHesaplaAsync(_sinav, CancellationToken.None);

        Assert.Equal(100m, SonucuGetir(ust).HamPuan);
        Assert.Equal(100m, SonucuGetir(ust).FinalPuani);
        Assert.Equal(0m, SonucuGetir(dusuk).HamPuan);
        Assert.Equal(10m, SonucuGetir(dusuk).FinalPuani);
    }

    [Fact]
    public async Task YenidenNotlama_sonra_anahtar_degisiklik_gunceller_puanlar()
    {
        Sorular(0, 0);
        Anahtar("A", ["A", "B"]);
        var s = Sayfa("A", "AA");
        await NotAsync();
        Assert.Equal(50m, SonucuGetir(s).HamPuan);

        var oge = _db.CevapAnahtarOgeleri.Single(i => i.Konum == 2);
        oge.DogruSecenekler = "A";
        await NotAsync();

        Assert.Equal(100m, SonucuGetir(s).HamPuan);
    }
}
