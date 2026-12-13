using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.OpticalTemplates;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;
using Sds.DataAccess.Seeding;
using Sds.Infrastructure.Auth;

namespace Sds.Application.Tests;

/// <summary>
/// 3.5 Cevap anahtarı ve optik şablon sürümleri: her kayıt bir sürüm, eski sürüm değişmez, eski sürüme dönülür;
/// puanlamada ve optik okumada kullanılan sürüm sınava işlenir; arşivdeki (kilitli) sınav yeni ayarlardan etkilenmez;
/// geçiş migration'ının yazdığı JSON uygulamanınkiyle aynı içerik sayılır; kurulumdaki şablonun da 1. sürümü vardır.
/// </summary>
public class SurumTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Sinav _sinav;
    private readonly Ogrenci _ali = new() { OgrenciNo = "600000001", TamAd = "Ali" };

    public SurumTestleri()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _sinav = new Sinav
        {
            DersId = ders.Id, Ad = "Vize", Tur = SinavTuru.Vize, Bicim = SinavBicimi.CokluSecim, SoruSayisi = 3,
            EnFazlaPuan = 30, KitapcikSayisi = 2, SkorlarDagitmaDinamik = true, OlusturanKullaniciId = _kurum.CsOgretmeni.Id
        };
        _kurum.Db.Sinavlar.Add(_sinav);
        for (var n = 1; n <= 3; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnFazlaSkorlar = 10 });
        _kurum.Db.Ogrenciler.Add(_ali);
        _kurum.Db.OptikKayitlar.Add(new OptikKayit
        {
            SinavId = _sinav.Id, SatirNumarasi = 1, Kitapcik = "A", HamCevaplar = "ABC", EslestirmeDurumu = EslestirmeDurumu.OtomatikEslesen, OnerilenOgrenciId = _ali.Id
        });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private NotlandirmaServisi Notlandirma => new(_kurum.Db);
    private CevapAnahtarServisi Anahtarlar => new(_kurum.Db, _kurum.Erisim, Notlandirma, _kurum.Guncel);
    private SinavSonucu Sonuc() => _kurum.Db.SinavSonuclari.AsNoTracking().Single(r => r.OgrenciId == _ali.Id);
    private Sinav SinavSatiri() => _kurum.Db.Sinavlar.AsNoTracking().Single(e => e.Id == _sinav.Id);

    private Task<CevapAnahtarDto> Anahtar(string kitapcik, string[] cevaplar, List<int>? sira = null) =>
        Anahtarlar.AyarlaAsync(_sinav.Id, kitapcik, new CevapAnahtarIstegi { Cevaplar = [.. cevaplar], SoruSirasi = sira }, default);

    [Fact]
    public async Task Gocurulen_json_mi_taninan_olarak_ayni_icerik()
    {
        // Geçiş migration'ının PostgreSQL'de yazdığı biçim (anahtarlar sıralı, boşluklu).
        _kurum.Db.SurumAnliklari.AddRange(
            new SurumAnligi { Cesit = Surumleme.CevapAnahtari, SahipId = _sinav.Id, Etiket = "A", Surum = 1,
                Icerik = """{"sira": null, "cevaplar": ["A", "B", ""]}""" },
            new SurumAnligi { Cesit = Surumleme.CevapAnahtari, SahipId = _sinav.Id, Etiket = "B", Surum = 1,
                Icerik = """{"sira": [3, 2, 1], "cevaplar": ["C", "B", "A"]}""" });
        await _kurum.Db.SaveChangesAsync();

        await Anahtar("A", ["A", "B", ""]);                 // aynı içerik
        await Anahtar("B", ["C", "B", "A"], [3, 2, 1]);     // aynı içerik, soru sırasıyla
        Assert.Equal(2, _kurum.Db.SurumAnliklari.Count(v => v.Cesit == Surumleme.CevapAnahtari)); // yeni sürüm açılmadı

        await Anahtar("A", ["A", "B", "C"]);
        Assert.Equal(2, _kurum.Db.SurumAnliklari.Single(v => v.Etiket == "A" && v.Surum == 2).Surum);
    }

    [Fact]
    public async Task GeriYukle_eski_surum_olusturur_yeni_surum_ve_yenidenNotlamalar()
    {
        await Anahtar("A", ["A", "B", "C"]);
        await Notlandirma.NotAsync(_sinav, default);
        _sinav.Durum = SinavDurumu.Tamamlanan;
        await _kurum.Db.SaveChangesAsync();
        Assert.Equal(30m, Sonuc().HamPuan);
        Assert.Equal(new Dictionary<string, int> { ["A"] = 1 }, JsonSerializer.Deserialize<Dictionary<string, int>>(SinavSatiri().CevapAnahtarSurumleri!));

        await Anahtar("A", ["A", "B", "D"]);                // yanlış düzeltme: tamamlanmışta yeniden puanlanır
        Assert.Equal(20m, Sonuc().HamPuan);
        Assert.Equal("""{"A":2}""", SinavSatiri().CevapAnahtarSurumleri);

        var geriYuklenen = await Anahtarlar.SurumGeriYukleAsync(_sinav.Id, "A", 1, default);
        Assert.Equal(["A", "B", "C"], geriYuklenen.Cevaplar);
        Assert.Equal(30m, Sonuc().HamPuan);
        Assert.Equal("""{"A":3}""", SinavSatiri().CevapAnahtarSurumleri);
        var surumler = await Anahtarlar.SurumlerAsync(_sinav.Id, default);
        Assert.Equal([3, 2, 1], surumler.Select(v => v.Surum));
        Assert.Contains("\"D\"", surumler.Single(v => v.Surum == 2).Icerik); // eski sürüm değişmeden durur

        await Anahtarlar.SilAsync(_sinav.Id, "A", default);
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Anahtarlar.SurumGeriYukleAsync(_sinav.Id, "A", 4, default)); // silinme sürümü
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Anahtarlar.SurumGeriYukleAsync(_sinav.Id, "A", 9, default));
    }

    [Fact]
    public async Task Kilitli_sinav_mi_degil_etkilenen_ile_yeni_ayarlar()
    {
        await Anahtar("A", ["A", "B", "C"]);
        await Notlandirma.NotAsync(_sinav, default);
        _sinav.Durum = SinavDurumu.Kilitli;
        await _kurum.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<CakismaHatasi>(() => Anahtar("A", ["D", "D", "D"]));
        await Assert.ThrowsAsync<CakismaHatasi>(() => Anahtarlar.SurumGeriYukleAsync(_sinav.Id, "A", 1, default));
        Assert.Equal(30m, Sonuc().HamPuan);
        Assert.Equal("""{"A":1}""", SinavSatiri().CevapAnahtarSurumleri);
    }

    [Fact]
    public async Task Optik_iceAktar_kayitlar_sablon_surum_ve_kullanilan_sablon_duzen_mi_dondurulmus()
    {
        _kurum.Olarak(_kurum.TeknikDekani);
        var sablonlar = new OptikSablonServisi(_kurum.Db, _kurum.Guncel);
        OptikSablonIstegi IstekNesnesi(string ad, int cevaplarBaslatmasi) => new()
        {
            Ad = ad, OgrenciNoBaslatma = 1, OgrenciNoBitis = 9, TamAdBaslatmasi = 10, TamAdBitisi = 20, KitapcikBaslatmasi = 21, KitapcikBitisi = 21,
            CevaplarBaslatmasi = cevaplarBaslatmasi, SecenekSayisi = 5, BosIsaret = " ", CokluIsaret = "*"
        };
        var t = await sablonlar.OlusturAsync(IstekNesnesi("Form", 22), default);
        await sablonlar.GuncelleAsync(t.Id, IstekNesnesi("Form 2", 22), default);   // yalnız ad: v2
        var sinav = await _kurum.Db.Sinavlar.FirstAsync(e => e.Id == _sinav.Id);
        sinav.OptikSablonId = t.Id;
        sinav.KitapcikSayisi = 1;
        _kurum.Db.OptikKayitlar.RemoveRange(_kurum.Db.OptikKayitlar.Where(r => r.SinavId == _sinav.Id));
        await _kurum.Db.SaveChangesAsync();

        _kurum.Olarak(_kurum.CsOgretmeni);
        var dize = "600000001Ali        AABC";
        await new OptikIceAktarmaServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Notlandirma)
            .IceAktarAsync(_sinav.Id, "optik.txt", "text/plain", Encoding.UTF8.GetBytes(dize + "\n"), default);
        Assert.Equal(2, SinavSatiri().OptikSablonSurumu);

        sinav.Durum = SinavDurumu.Kilitli;
        await _kurum.Db.SaveChangesAsync();
        _kurum.Olarak(_kurum.TeknikDekani);
        // Kilitli sınavda kullanılan şablonun alan düzeni değişmez (sınavın optiği farklı okunurdu); ad değişebilir (v3).
        await Assert.ThrowsAsync<CakismaHatasi>(() => sablonlar.GuncelleAsync(t.Id, IstekNesnesi("Form 2", 23), default));
        await sablonlar.GuncelleAsync(t.Id, IstekNesnesi("Form 3", 22), default);
        Assert.Equal([3, 2, 1], (await sablonlar.SurumlerAsync(t.Id, default)).Select(v => v.Surum));
        Assert.Equal(2, SinavSatiri().OptikSablonSurumu); // sınavın okunduğu sürüm değişmez
    }

    [Fact]
    public async Task Varsayilan_sablon_olusturulan_icinde_kurulum_var_ilk_surum()
    {
        var ad = Guid.NewGuid().ToString();
        await using var sp = new ServiceCollection()
            .AddDbContext<UygulamaDbBaglami>(o => o.UseInMemoryDatabase(ad))
            .AddScoped<IUygulamaDbBaglami>(s => s.GetRequiredService<UygulamaDbBaglami>())
            .AddSingleton<ISifreOzetleyicisi, BcryptSifreOzetleyicisi>()
            .BuildServiceProvider();
        await DbTohumlayicisi.TohumVarsayilanSablonAsync(sp);

        using var kapsam = sp.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
        var sablon = await db.OptikSablonlar.SingleAsync();
        var surumler = await Surumleme.ListeleAsync(db, Surumleme.OptikSablon, sablon.Id, default);
        Assert.Equal((1, "Sistem"), (surumler.Single().Surum, surumler.Single().Olusturan));
        Assert.Contains("Standart Optik Form", surumler.Single().Icerik);
    }
}
