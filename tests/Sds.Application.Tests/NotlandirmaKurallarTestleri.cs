using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Application.Terms;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 1.5 Sürümlü not kuralları. Kabul kriteri 7: arşivdeki (ve kapalı) dönemler yeni ayarlardan etkilenmez.
/// </summary>
public class NotlandirmaKurallarTestleri
{
    private readonly TestKurumu _kurum = new();
    private NotKurallariServisi Kurallar => _kurum.Kurallar;

    /// <summary>Varsayılan kurallar; AA alt sınırı ve diğer alanlar değiştirilebilir.</summary>
    private NotKurallariIstegi Istek(AkademikDonem kimden, decimal aaEnAz = 90, string gecen = "DD",
        decimal zayif = 50, decimal iyi = 70, int agirlik = 40, decimal enAzFinal = 50) => new()
    {
        HarfNotlari = NotlandirmaPolitikasi.VarsayilanHarfNotlari.Select(b => b.Harf == "AA" ? b with { EnAz = aaEnAz } : b).ToList(),
        GecenHarf = gecen, GecenPuan = 50, EnAzFinalPuani = enAzFinal, VarsayilanVizeAgirligi = agirlik,
        CiktiZayifEsik = zayif, CiktiIyiEsik = iyi, KaynakDonemId = kimden.Id, Not = "Senato kararı"
    };

    private AkademikDonem Donem(string yil, Donem sezon, DonemDurumu durum = DonemDurumu.Acik)
    {
        var donem = new AkademikDonem
        {
            FakulteId = _kurum.Teknik.Id, Yil = yil, Sezon = sezon, Durum = durum, NotlandirmaKuralSetId = _kurum.TeknikKurallari.Id
        };
        _kurum.Db.AkademikDonemler.Add(donem);
        _kurum.Db.SaveChanges();
        return donem;
    }

    private Guid KurallariGetir(AkademikDonem donem) => _kurum.Db.AkademikDonemler.Single(t => t.Id == donem.Id).NotlandirmaKuralSetId;

    [Fact]
    public async Task Yeni_surum_uygular_icin_acik_donemler_den_gecerli_donem_but_degil_icin_kapali_veya_arsivlenen()
    {
        var arsivlenen = Donem("2024-2025", Core.Enums.Donem.Bahar, DonemDurumu.Arsivlenen);
        var kapali = Donem("2025-2026", Core.Enums.Donem.Guz, DonemDurumu.Kapali);
        var oncekiAcik = Donem("2025-2026", Core.Enums.Donem.Bahar);   // yürürlükten önce, açık
        var sonraki = Donem("2027-2028", Core.Enums.Donem.Guz);           // yürürlükten sonra, açık

        var v2 = await Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi, aaEnAz: 95), default);

        Assert.Equal(2, v2.Surum);
        Assert.Equal(v2.Id, KurallariGetir(_kurum.TeknikDonemi));
        Assert.Equal(v2.Id, KurallariGetir(sonraki));
        Assert.Equal(_kurum.TeknikKurallari.Id, KurallariGetir(oncekiAcik));
        Assert.Equal(_kurum.TeknikKurallari.Id, KurallariGetir(kapali));
        Assert.Equal(_kurum.TeknikKurallari.Id, KurallariGetir(arsivlenen));
        Assert.Equal(_kurum.EngKurallari.Id, KurallariGetir(_kurum.EngDonemi)); // başka fakülte etkilenmez
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), v2.GecerliTarih); // tarih verilmezse yayım günü

        // Yönerge: "yürürlük tarihi ve dönem belirtilerek sürümlenir".
        var r = Istek(_kurum.TeknikDonemi, aaEnAz: 96);
        var v3 = await Kurallar.YayinlaAsync(new NotKurallariIstegi
        {
            HarfNotlari = r.HarfNotlari, GecenHarf = r.GecenHarf, GecenPuan = r.GecenPuan, EnAzFinalPuani = r.EnAzFinalPuani,
            VarsayilanVizeAgirligi = r.VarsayilanVizeAgirligi, CiktiZayifEsik = r.CiktiZayifEsik,
            CiktiIyiEsik = r.CiktiIyiEsik, KaynakDonemId = r.KaynakDonemId, Not = r.Not,
            GecerliTarih = new DateOnly(2027, 2, 1)
        }, default);
        Assert.Equal(new DateOnly(2027, 2, 1), v3.GecerliTarih);
    }

    [Fact]
    public async Task Arsivlenen_donem_korur_its_harf_notlar_sonra_kurallar_degisiklik()
    {
        var arsivlenen = Donem("2024-2025", Core.Enums.Donem.Bahar, DonemDurumu.Arsivlenen);
        var eskiDers = _kurum.Ders(_kurum.Cs, arsivlenen);
        var yeniDers = _kurum.Ders(_kurum.Cs);

        await Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi, aaEnAz: 95), default);

        var eskiPolitika = await Kurallar.DersIcinAsync(eskiDers.Id, default);
        var yeniPolitika = await Kurallar.DersIcinAsync(yeniDers.Id, default);
        Assert.Equal("AA", eskiPolitika.Harf(92));
        Assert.Equal("BA", yeniPolitika.Harf(92));
        Assert.Equal(1, eskiPolitika.Surum);
        Assert.Equal(2, yeniPolitika.Surum);
    }

    [Fact]
    public async Task Donem_not_kullanir_the_ders_donem_kurallar()
    {
        var ders = _kurum.Ders(_kurum.Cs);
        await Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi, enAzFinal: 60), default);

        var politika = await Kurallar.DersIcinAsync(ders.Id, default);

        Assert.Equal("FF", DonemNotu.Hesapla(80, 55, null, 40, politika).Harf); // 55 < 60
    }

    [Fact]
    public async Task Yeni_donem_baslar_ile_the_enSon_surum()
    {
        var v2 = await Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi, aaEnAz: 95), default);

        var olusturulan = await new AkademikDonemServisi(_kurum.Db, _kurum.Kurum, Kurallar)
            .OlusturAsync(new AkademikDonemIstegi { Yil = "2026-2027", Sezon = Core.Enums.Donem.Bahar }, default);

        Assert.Equal(v2.Id, _kurum.Db.AkademikDonemler.Single(t => t.Id == olusturulan.Id).NotlandirmaKuralSetId);
    }

    [Fact]
    public async Task Ilk_donem_ait_a_fakulte_olmadan_kurallar_getirir_surum_bir_den_varsayilanlar()
    {
        var fakulte = new Fakulte { Ad = "Yeni" };
        var bolum = new Bolum { Ad = "Bölüm", FakulteId = fakulte.Id, Fakulte = fakulte };
        var dekan = new Kullanici { Eposta = "d@x", TamAd = "d", Roller = KullaniciRolleri.Dekan, BolumId = bolum.Id, SifreKarmasi = "x" };
        _kurum.Db.AddRange(fakulte, bolum, dekan);
        _kurum.Db.SaveChanges();
        _kurum.Olarak(dekan);

        var olusturulan = await new AkademikDonemServisi(_kurum.Db, _kurum.Kurum, Kurallar)
            .OlusturAsync(new AkademikDonemIstegi { Yil = "2026-2027", Sezon = Core.Enums.Donem.Guz }, default);

        var set = _kurum.Db.NotlandirmaKuralKumeleri.Single(r => r.FakulteId == fakulte.Id);
        Assert.Equal(1, set.Surum);
        Assert.Equal(set.Id, _kurum.Db.AkademikDonemler.Single(t => t.Id == olusturulan.Id).NotlandirmaKuralSetId);
    }

    [Fact]
    public async Task Yeni_ders_alir_varsayilan_vize_agirlik_den_kurallar()
    {
        await Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi, agirlik: 30), default);
        _kurum.Olarak(_kurum.CsBaskani);

        var ders = await _kurum.Dersler.OlusturAsync(new DersIstegi
        {
            Kod = "BM300", Ad = "Ağırlık", BolumId = _kurum.Cs.Id, AkademikDonemId = _kurum.TeknikDonemi.Id
        }, default);
        var acikAgirlik = await _kurum.Dersler.OlusturAsync(new DersIstegi
        {
            Kod = "BM301", Ad = "Ağırlık", BolumId = _kurum.Cs.Id, AkademikDonemId = _kurum.TeknikDonemi.Id, VizeAgirligi = 50
        }, default);

        Assert.Equal(30, ders.VizeAgirligi);
        Assert.Equal(50, acikAgirlik.VizeAgirligi);
    }

    [Fact]
    public async Task Cikti_esikler_gel_den_kurallar()
    {
        var ders = _kurum.Ders(_kurum.Cs);
        await Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi, zayif: 60, iyi: 80), default);
        var politika = await Kurallar.DersIcinAsync(ders.Id, default);

        Assert.Equal("Yetersiz", politika.CiktiDuzeyi(55));
        Assert.Equal("Gelişmeli", politika.CiktiDuzeyi(75));
        Assert.Equal("Yeterli", politika.CiktiDuzeyi(80));
    }

    [Fact]
    public async Task Surumler_are_listelenen_ile_their_donemler()
    {
        Donem("2024-2025", Core.Enums.Donem.Bahar, DonemDurumu.Arsivlenen);
        await Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi, aaEnAz: 95), default);

        var listeleme = await Kurallar.ListeleAsync(default);

        Assert.Equal([2, 1], listeleme.Select(v => v.Surum));
        Assert.Contains("2026-2027 Güz (Açık)", listeleme[0].Donemler);
        Assert.Contains("2024-2025 Bahar (Arşiv)", listeleme[1].Donemler);
        Assert.Equal("2026-2027 Güz", listeleme[0].GecerlilikBaslangici);
        Assert.Equal(95, listeleme[0].HarfNotlari.Single(b => b.Harf == "AA").EnAz);
    }

    // ---------- Doğrulama ve yetki ----------

    [Fact]
    public async Task Kapali_donem_yapamaz_be_the_gecerli_donem()
    {
        var kapali = Donem("2025-2026", Core.Enums.Donem.Guz, DonemDurumu.Kapali);

        var ex = await Assert.ThrowsAsync<HataliIstekHatasi>(() => Kurallar.YayinlaAsync(Istek(kapali), default));
        Assert.Equal(nameof(NotKurallariIstegi.KaynakDonemId), ex.Alan);
    }

    [Fact]
    public async Task Baska_fakulte_donem_yapamaz_be_the_gecerli_donem() =>
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Kurallar.YayinlaAsync(Istek(_kurum.EngDonemi), default));

    [Theory]
    [InlineData("XX", 50, 70)]   // geçer harf aralıklarda yok
    [InlineData("DD", 70, 70)]   // yetersiz eşiği yeterliden küçük değil
    public async Task Gecersiz_kurallar_are_reddedilen(string gecen, decimal zayif, decimal iyi) =>
        await Assert.ThrowsAsync<HataliIstekHatasi>(() =>
            Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi, gecen: gecen, zayif: zayif, iyi: iyi), default));

    [Fact]
    public async Task Araliklar_must_have_a_sifir_taban_ve_benzersiz_harfler()
    {
        var yokSifir = Istek(_kurum.TeknikDonemi);
        yokSifir = new NotKurallariIstegi
        {
            HarfNotlari = yokSifir.HarfNotlari.Where(b => b.EnAz > 0).ToList(), GecenHarf = "DD",
            KaynakDonemId = _kurum.TeknikDonemi.Id, Not = "x x x"
        };
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Kurallar.YayinlaAsync(yokSifir, default));

        var yinelenen = new NotKurallariIstegi
        {
            HarfNotlari = [new("AA", 50, 4), new("AA", 0, 0)], GecenHarf = "AA",
            KaynakDonemId = _kurum.TeknikDonemi.Id, Not = "x x x"
        };
        await Assert.ThrowsAsync<HataliIstekHatasi>(() => Kurallar.YayinlaAsync(yinelenen, default));
    }

    [Fact]
    public async Task Yalniz_dekan_yayinlar_kurallar()
    {
        foreach (var kullanici in new[] { _kurum.CsBaskani, _kurum.CsOgretmeni })
        {
            _kurum.Olarak(kullanici);
            await Assert.ThrowsAsync<YasakHatasi>(() => Kurallar.YayinlaAsync(Istek(_kurum.TeknikDonemi), default));
        }
        Assert.Equal(1, _kurum.Db.NotlandirmaKuralKumeleri.Count(r => r.FakulteId == _kurum.Teknik.Id));
    }

    [Fact]
    public void Donem_sira_mi_yil_then_guz_bahar_yaz()
    {
        AkademikDonem T(string y, Donem s) => new() { Yil = y, Sezon = s };

        Assert.True(NotKurallariServisi.AyniVeyaSonraMi(T("2026-2027", Core.Enums.Donem.Bahar), T("2026-2027", Core.Enums.Donem.Guz)));
        Assert.True(NotKurallariServisi.AyniVeyaSonraMi(T("2027-2028", Core.Enums.Donem.Guz), T("2026-2027", Core.Enums.Donem.Yaz)));
        Assert.False(NotKurallariServisi.AyniVeyaSonraMi(T("2026-2027", Core.Enums.Donem.Guz), T("2026-2027", Core.Enums.Donem.Bahar)));
        Assert.True(NotKurallariServisi.AyniVeyaSonraMi(T("2026-2027", Core.Enums.Donem.Guz), T("2026-2027", Core.Enums.Donem.Guz)));
    }
}
