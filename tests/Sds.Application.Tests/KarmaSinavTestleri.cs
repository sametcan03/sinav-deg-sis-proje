using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 3.3 Karma sınav (1..k çoktan seçmeli, k+1..n açık uçlu), 3.4 puan tablosu ve gerekçe,
/// 3.5 cevap anahtarı sürümleri.
/// </summary>
public class KarmaSinavTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Ders _ders;
    private readonly Sinav _sinav;
    private readonly Ogrenci _ali = new() { OgrenciNo = "100000001", TamAd = "Ali" };
    private readonly Ogrenci _ayse = new() { OgrenciNo = "100000002", TamAd = "Ayşe" };

    public KarmaSinavTestleri()
    {
        _ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        // 4 soru, 100 puan: 1-2 çoktan seçmeli (25'er), 3-4 açık uçlu (25'er).
        _sinav = new Sinav
        {
            DersId = _ders.Id, Ad = "Karma Vize", Bicim = SinavBicimi.Karma, SoruSayisi = 4, CokluSecimSayisi = 2,
            EnFazlaPuan = 100, KitapcikSayisi = 1, SkorlarDagitmaDinamik = true
        };
        _kurum.Db.Sinavlar.Add(_sinav);
        for (var n = 1; n <= 4; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnFazlaSkorlar = 25 });
        _kurum.Db.Ogrenciler.AddRange(_ali, _ayse);
        _kurum.Db.SinavOgrencileri.AddRange(new SinavOgrencisi { SinavId = _sinav.Id, OgrenciId = _ali.Id },
            new SinavOgrencisi { SinavId = _sinav.Id, OgrenciId = _ayse.Id });
        _kurum.Db.OptikKayitlar.Add(new OptikKayit
        {
            SinavId = _sinav.Id, SatirNumarasi = 1, Kitapcik = "A", HamCevaplar = "AB", EslestirmeDurumu = EslestirmeDurumu.OtomatikEslesen,
            OnerilenOgrenciId = _ali.Id
        });
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private NotlandirmaServisi Notlandirma => new(_kurum.Db);
    private PuanTabloServisi Tablo => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Notlandirma);
    private CevapAnahtarServisi Anahtarlar => new(_kurum.Db, _kurum.Erisim, Notlandirma, _kurum.Guncel);

    private static PuanTabloIstegi Satirlar(params (Guid Ogrenci, decimal?[] Puanlar)[] satirlar) =>
        new() { Satirlar = satirlar.Select(r => new PuanTabloSatirIstegi { OgrenciId = r.Ogrenci, Puanlar = r.Puanlar.ToList() }).ToList() };

    private SinavSonucu Sonuc(Ogrenci s) => _kurum.Db.SinavSonuclari.Include(r => r.Cevaplar).AsNoTracking().Single(r => r.OgrenciId == s.Id);

    [Fact]
    public async Task Karma_sinav_ekler_optik_ve_acik_puanlar()
    {
        // Anahtar: 1=A, 2=C. Ali 1'i doğru, 2'yi yanlış yaptı → 25 puan.
        await Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "C"] }, default);
        await Notlandirma.NotAsync(_sinav, default);
        Assert.Equal(25m, Sonuc(_ali).HamPuan);

        // Açık uçlu: Ali 20 + 10, Ayşe (optikte yok) yalnızca açık uçlu 15 + 5.
        await Tablo.KaydetAsync(_sinav.Id, Satirlar((_ali.Id, [20, 10]), (_ayse.Id, [15, 5])), default);

        Assert.Equal(55m, Sonuc(_ali).HamPuan);
        Assert.Equal(KatilimDurumu.Katildi, Sonuc(_ayse).Katilim);
        Assert.Equal(20m, Sonuc(_ayse).HamPuan);

        // Optik yeniden puanlanınca açık uçlu puanlar korunur.
        await Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "B"] }, default);
        await Notlandirma.NotAsync(_sinav, default);
        Assert.Equal(80m, Sonuc(_ali).HamPuan);
    }

    [Fact]
    public async Task Cevap_anahtar_kapsar_yalniz_coklu_secim_parca()
    {
        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "B", "C", "D"] }, default));
    }

    [Fact]
    public async Task Tablo_gosterir_yalniz_acik_sorular_ve_dogrular_skorlar()
    {
        var tablo = await Tablo.GetirAsync(_sinav.Id, default);
        Assert.Equal([3, 4], tablo.Sorular.Select(q => q.Numara));
        Assert.Equal(2, tablo.Satirlar.Count);

        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Tablo.KaydetAsync(_sinav.Id, Satirlar((_ali.Id, [30, 0])), default));
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Tablo.KaydetAsync(_sinav.Id, Satirlar((_ali.Id, [10])), default));
    }

    [Fact]
    public async Task Her_degisiklik_ait_an_girilen_puan_gerektirir_gerekce_ve_mi_kaydedilen()
    {
        await Tablo.KaydetAsync(_sinav.Id, Satirlar((_ali.Id, [20, 10])), default);
        Assert.Empty(_kurum.Db.PuanDegisiklikleri); // ilk giriş değişiklik sayılmaz, gerekçe istemez

        // Taslakta da tamamlanmışta da: girilmiş puan değişiyorsa gerekçe zorunlu (yönerge: her değişiklikte gerekçe).
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Tablo.KaydetAsync(_sinav.Id, Satirlar((_ali.Id, [18, 10])), default));
        Assert.Empty(_kurum.Db.PuanDegisiklikleri);
        await Tablo.KaydetAsync(_sinav.Id, new PuanTabloIstegi
            { Satirlar = [new PuanTabloSatirIstegi { OgrenciId = _ali.Id, Puanlar = [18, 10] }], Gerekce = "Okuma hatası" }, default);
        Assert.Single(_kurum.Db.PuanDegisiklikleri);

        _sinav.Durum = SinavDurumu.Tamamlanan;
        await _kurum.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Tablo.KaydetAsync(_sinav.Id, new PuanTabloIstegi
            { Satirlar = [new PuanTabloSatirIstegi { OgrenciId = _ali.Id, Puanlar = [22, 10] }], Gerekce = "kısa" }, default));

        var degisen = await Tablo.KaydetAsync(_sinav.Id, new PuanTabloIstegi
        {
            Satirlar = [new PuanTabloSatirIstegi { OgrenciId = _ali.Id, Puanlar = [22, null] }], Gerekce = "İtiraz sonrası yeniden okundu"
        }, default);
        Assert.Equal(2, degisen); // 3. soru 18→22, 4. soru 10→girilmedi

        var gecmis = await Tablo.GecmisAsync(_sinav.Id, default);
        Assert.Equal(3, gecmis.Count);
        Assert.All(gecmis, h => Assert.False(string.IsNullOrEmpty(h.Gerekce)));
        var q3 = gecmis.Single(h => h.SoruNumarasi == 3 && h.YeniPuan == 22);
        Assert.Equal(("İtiraz sonrası yeniden okundu", 18m), (q3.Gerekce, q3.EskiPuan!.Value));
        Assert.Null(gecmis.Single(h => h.SoruNumarasi == 4).YeniPuan);
        Assert.All(gecmis, h => Assert.False(string.IsNullOrEmpty(h.DegistirenKisi)));
    }

    [Fact]
    public async Task Yardimci_yapamaz_gor_diger_ders_tablo_ve_kilitli_sinav_reddeder_degisiklikler()
    {
        _kurum.Olarak(_kurum.EeOgretmeni);
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => Tablo.GetirAsync(_sinav.Id, default));

        _kurum.Olarak(_kurum.CsOgretmeni);
        _sinav.Durum = SinavDurumu.Kilitli;
        await _kurum.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<CakismaHatasi>(() => Tablo.KaydetAsync(_sinav.Id, Satirlar((_ali.Id, [1, 1])), default));
    }

    [Fact]
    public async Task Cevap_anahtar_kaydeder_are_surumlu()
    {
        await Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "C"] }, default);
        await Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "C"] }, default); // aynı içerik: yeni sürüm yok
        await Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "B"] }, default);

        var surumler = await Anahtarlar.SurumlerAsync(_sinav.Id, default);
        Assert.Equal([2, 1], surumler.Select(v => v.Surum));
        Assert.Contains("\"B\"", surumler[0].Icerik);
        Assert.Contains("\"C\"", surumler[1].Icerik); // eski sürüm değişmeden durur
    }
}
