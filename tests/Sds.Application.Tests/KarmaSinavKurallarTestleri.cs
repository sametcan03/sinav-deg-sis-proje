using Sds.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 3.3 Karma sınav, yönergedeki puanlama kurallarıyla: ham not soru puanlarından (optik + açık uçlu), iptal soru,
/// birden fazla doğru şık, farklı kitapçık, bonus ve sınıf listesi; sonuç sayıları yalnız çoktan seçmeli kısımda;
/// veri varken soru düzeni değiştirilemez; rapor iki kısmı kendi türüne göre analiz eder.
/// </summary>
public class KarmaSinavKurallarTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly Sinav _sinav;
    private readonly List<Ogrenci> _s = [];

    /// <summary>6 soru, 60 puan (10'ar): 1–4 çoktan seçmeli (A, B kitapçığı), 5–6 açık uçlu.</summary>
    public KarmaSinavKurallarTestleri()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _sinav = new Sinav
        {
            DersId = ders.Id, Ad = "Karma", Tur = SinavTuru.Vize, Bicim = SinavBicimi.Karma, SoruSayisi = 6,
            CokluSecimSayisi = 4, EnFazlaPuan = 60, KitapcikSayisi = 2, SkorlarDagitmaDinamik = true,
            CokluDogruIzinVermeSecenekleri = true, OlusturanKullaniciId = _kurum.CsOgretmeni.Id
        };
        _kurum.Db.Sinavlar.Add(_sinav);
        for (var n = 1; n <= 6; n++)
            _kurum.Db.SinavSorulari.Add(new SinavSorusu { SinavId = _sinav.Id, Numara = n, EnFazlaSkorlar = 10 });
        for (var i = 0; i < 3; i++)
        {
            var st = new Ogrenci { OgrenciNo = $"80000000{i}", TamAd = $"Öğrenci {i}" };
            _s.Add(st);
            _kurum.Db.SinavOgrencileri.Add(new SinavOgrencisi { SinavId = _sinav.Id, OgrenciId = st.Id });
        }
        _kurum.Db.Ogrenciler.AddRange(_s);
        _kurum.Db.SaveChanges();
        _kurum.Olarak(_kurum.CsOgretmeni);
    }

    private NotlandirmaServisi Notlandirma => new(_kurum.Db);
    private CevapAnahtarServisi Anahtarlar => new(_kurum.Db, _kurum.Erisim, Notlandirma, _kurum.Guncel);
    private PuanTabloServisi Tablo => new(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Notlandirma);
    private SonucServisi Sonuclar => new(_kurum.Db, _kurum.Erisim, Notlandirma, new OptikIceAktarmaServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Notlandirma), _kurum.Kurallar);

    private void Sayfa(int ogrenci, string kitapcik, string cevaplar) => _kurum.Db.OptikKayitlar.Add(new OptikKayit
    {
        SinavId = _sinav.Id, SatirNumarasi = ogrenci + 1, Kitapcik = kitapcik, HamCevaplar = cevaplar,
        EslestirmeDurumu = EslestirmeDurumu.OtomatikEslesen, OnerilenOgrenciId = _s[ogrenci].Id
    });

    private async Task Acik(params (int Ogrenci, decimal? Q5, decimal? Q6)[] satirlar) =>
        await Tablo.KaydetAsync(_sinav.Id, new PuanTabloIstegi
        {
            Satirlar = satirlar.Select(r => new PuanTabloSatirIstegi { OgrenciId = _s[r.Ogrenci].Id, Puanlar = [r.Q5, r.Q6] }).ToList()
        }, default);

    private SinavSonucu Sonuc(int i) => _kurum.Db.SinavSonuclari.Include(r => r.Cevaplar).AsNoTracking().Single(r => r.OgrenciId == _s[i].Id);

    /// <summary>A anahtarı: 1=A, 2=BC (iki doğru), 3=C, 4=D. B kitapçığında sıra ters (B'nin 1. sırası A'nın 4. sorusu).</summary>
    private async Task AnahtarlarAsync(string q3 = "C")
    {
        await Anahtarlar.AyarlaAsync(_sinav.Id, "A", new CevapAnahtarIstegi { Cevaplar = ["A", "BC", q3, "D"] }, default);
        await Anahtarlar.AyarlaAsync(_sinav.Id, "B", new CevapAnahtarIstegi { Cevaplar = ["D", q3, "BC", "A"], SoruSirasi = [4, 3, 2, 1] }, default);
    }

    [Fact]
    public async Task Kitapciklar_ve_coklu_dogru_secenekler_icinde_optik_parca_acik_parca_eklenen()
    {
        await AnahtarlarAsync();
        Sayfa(0, "A", "ACCD");     // 4 doğru (2. soruda C de doğru)
        Sayfa(1, "B", "DCBA");     // B sırasıyla: 4=D, 3=C, 2=B, 1=A → 4 doğru
        Sayfa(2, "A", "AB*?");     // 1, 2 doğru; 3 çift işaret, 4 tanınmayan → 20
        await _kurum.Db.SaveChangesAsync();
        await Notlandirma.NotAsync(_sinav, default);
        await Acik((0, 10, 5), (1, 0, 0), (2, 7.5m, null));

        Assert.Equal(55m, Sonuc(0).HamPuan);   // 40 + 15
        Assert.Equal(40m, Sonuc(1).HamPuan);   // 40 + 0
        Assert.Equal(27.5m, Sonuc(2).HamPuan); // 20 + 7,5
        // B kitapçığı cevapları asıl (A) soru numarasına çevrildi.
        var q = _kurum.Db.SinavSorulari.AsNoTracking().Where(x => x.SinavId == _sinav.Id).ToDictionary(x => x.Numara, x => x.Id);
        Assert.Equal("A", Sonuc(1).Cevaplar.Single(a => a.SinavSoruId == q[1]).VerilenSecenek);
    }

    [Fact]
    public async Task Iptal_optik_soru_verir_tam_skorlar_ve_korur_toplam()
    {
        await AnahtarlarAsync(q3: "");   // 3. soru iptal
        Sayfa(0, "A", "AB-D");
        await _kurum.Db.SaveChangesAsync();
        await Notlandirma.NotAsync(_sinav, default);
        await Acik((0, 10, 10));

        Assert.Equal(60m, Sonuc(0).HamPuan); // iptal edilen 3. sorunun 10 puanı herkese; toplam yine 60'ı aşmaz
        var skorlar = NotlandirmaServisi.SoruSkorlari(_sinav, _kurum.Db.SinavSorulari.Where(x => x.SinavId == _sinav.Id).ToList(), [3]);
        Assert.Equal(60m, skorlar.Values.Sum());
        Assert.Equal(10m, skorlar[5]);          // açık uçlu tavan değişmez
    }

    [Fact]
    public async Task Bonus_mi_eklenen_ve_sinirlanan_icin_enFazla_puan()
    {
        await AnahtarlarAsync();
        Sayfa(0, "A", "ABCD");
        Sayfa(1, "A", "A---");
        await _kurum.Db.SaveChangesAsync();
        await Notlandirma.NotAsync(_sinav, default);
        await Acik((0, 10, 8), (1, 2, 0));

        await new DuzeltmeServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, null!, Notlandirma)
            .BonusEkleAsync(_sinav.Id, new BonusIstegi { Miktar = 5, Gerekce = "Proje katkısı" }, default);

        Assert.Equal((58m, 60m), (Sonuc(0).HamPuan!.Value, Sonuc(0).FinalPuani!.Value)); // 58 + 5 → 60 tavan
        Assert.Equal((12m, 17m), (Sonuc(1).HamPuan!.Value, Sonuc(1).FinalPuani!.Value));
        Assert.Equal(KatilimDurumu.Devamsiz, Sonuc(2).Katilim); // sınıf listesinde, optikte ve tabloda yok
    }

    private sealed class DenetimYazicisi : IDenetimGunlukYazicisi
    {
        public List<DenetimGirdisi> Girdiler { get; } = [];
        public Task YazAsync(DenetimGirdisi girdi, CancellationToken ct) { Girdiler.Add(girdi); return Task.CompletedTask; }
    }

    [Fact]
    public async Task Kaldirma_bonus_den_tamamlanan_sinav_gerektirir_a_gerekce_ve_mi_denetlenen()
    {
        await AnahtarlarAsync();
        Sayfa(0, "A", "ABCD");
        await _kurum.Db.SaveChangesAsync();
        await Notlandirma.NotAsync(_sinav, default);
        await Acik((0, 2, 0));
        var denetim = new DenetimYazicisi();
        var servis = new DuzeltmeServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, null!, Notlandirma, denetim);
        await servis.BonusEkleAsync(_sinav.Id, new BonusIstegi { Miktar = 5, Gerekce = "Katılım" }, default);
        _sinav.Durum = SinavDurumu.Tamamlanan;
        await _kurum.Db.SaveChangesAsync();

        // Yönerge 3: her not değişikliğinde gerekçe saklanır.
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => servis.TemizleAsync(_sinav.Id, null, default));
        Assert.Equal(47m, Sonuc(0).FinalPuani);
        await servis.TemizleAsync(_sinav.Id, null, default, "Yanlış öğrenciye verilmişti");
        Assert.Equal(42m, Sonuc(0).FinalPuani);
        var girdi = Assert.Single(denetim.Girdiler);
        Assert.Contains("Yanlış öğrenciye verilmişti", girdi.Ozet);
    }

    [Fact]
    public async Task Sonuc_sayilar_kapsa_yalniz_optik_parca()
    {
        await AnahtarlarAsync();
        Sayfa(0, "A", "AB-D");  // 3 doğru, 1 boş
        await _kurum.Db.SaveChangesAsync();
        await Notlandirma.NotAsync(_sinav, default);
        await Acik((0, 10, 0));

        var r = (await Sonuclar.ListeleAsync(_sinav.Id, default)).Single(x => x.OgrenciId == _s[0].Id);
        Assert.Equal((3, 0, 1), (r.DogruSayi, r.YanlisSayi, r.BosSayi)); // açık uçlu 5–6 sayılmaz
    }

    [Fact]
    public async Task Soru_duzen_yapamaz_degisiklik_sonra_veri()
    {
        var sinavlar = new SinavServisi(_kurum.Db, _kurum.Guncel, _kurum.Kapsam, _kurum.Erisim, Notlandirma,
            new OptikIceAktarmaServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Notlandirma));
        SinavIstegi IstekNesnesi(int k, int n = 6) => new()
        {
            Ad = "Karma", SinavTarihi = new DateOnly(2026, 11, 1), Tur = SinavTuru.Vize, Bicim = SinavBicimi.Karma,
            SoruSayisi = n, CokluSecimSayisi = k, EnFazlaPuan = 60, KitapcikSayisi = 2, SkorlarDagitmaDinamik = true,
            CokluDogruIzinVermeSecenekleri = true
        };
        // Sınıf listesi dışında veri yokken k değişebilir (sınıf listesi de veri sayılır; önce listeyi kaldır).
        _kurum.Db.SinavOgrencileri.RemoveRange(_kurum.Db.SinavOgrencileri.Where(x => x.SinavId == _sinav.Id));
        await _kurum.Db.SaveChangesAsync();
        var dto = await sinavlar.GuncelleAsync(_sinav.Id, IstekNesnesi(3), default);
        Assert.Equal(3, dto.CokluSecimSayisi);

        await Acik();  // boş kayıt değil; optik ekleyerek veri oluştur
        Sayfa(0, "A", "ABC");
        await _kurum.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => sinavlar.GuncelleAsync(_sinav.Id, IstekNesnesi(4), default));
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => sinavlar.GuncelleAsync(_sinav.Id, IstekNesnesi(3, 7), default));
    }

    [Fact]
    public async Task Rapor_analizler_her_parca_ile_its_kendi_cesit()
    {
        await AnahtarlarAsync();
        Sayfa(0, "A", "ABCD");
        Sayfa(1, "A", "BBCA");
        Sayfa(2, "A", "A---");
        await _kurum.Db.SaveChangesAsync();
        await Notlandirma.NotAsync(_sinav, default);
        await Acik((0, 10, 10), (1, 5, 0), (2, 0, 2.5m));

        var rapor = await new RaporServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, Notlandirma, new KaydedenAi("{}"), _kurum.Kurallar)
            .KurAsync(_sinav.Id, default);

        Assert.All(rapor.Sorular.Where(q => q.Numara <= 4), q => Assert.NotNull(q.SecenekOranlari));
        Assert.All(rapor.Sorular.Where(q => q.Numara > 4), q => Assert.NotNull(q.PuanKutulari));
        Assert.Equal(50m, rapor.Sorular.Single(q => q.Numara == 5).DogruOran); // (10 + 5 + 0) / 30
        Assert.Equal("Cronbach alfa", rapor.Guvenirlik!.Yontem);                   // karma: puan üzerinden
        Assert.Equal(3, rapor.Sinav.OgrenciSayisi);
    }
}
