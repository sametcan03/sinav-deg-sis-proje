using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 3.1–3.2 Değerlendirme planı uçtan uca (dönem raporu üzerinden): bileşen adedi ve ağırlığı, aynı türden sınavların
/// eşit ağırlıklı ortalaması, bütünlemenin yalnızca finalin yerine geçmesi, tek finalli ve proje ağırlıklı ders,
/// final alt sınırı ve devamsızlıkta FF, varsayılan planın not kurallarından gelmesi, kapalı/arşiv dönemde
/// değiştirilememe ve eski "vize %X" derslerinin geçişten sonra aynı notu vermesi.
/// </summary>
public class DonemPlanTestleri
{
    private readonly TestKurumu _kurum = new();
    private readonly List<Ogrenci> _ogrenciler = [];

    public DonemPlanTestleri()
    {
        for (var i = 0; i < 4; i++)
            _ogrenciler.Add(new Ogrenci { OgrenciNo = $"70000000{i}", TamAd = $"Öğrenci {i}" });
        _kurum.Db.Ogrenciler.AddRange(_ogrenciler);
        _kurum.Db.SaveChanges();
    }

    private DonemRaporServisi Donemler => new(_kurum.Db, _kurum.Kapsam, _kurum.Kurallar,
        new RaporServisi(_kurum.Db, _kurum.Guncel, _kurum.Erisim, new NotlandirmaServisi(_kurum.Db), new KaydedenAi("{}"), _kurum.Kurallar));

    private Ders Ders(params DegerlendirmeBileseni[] plan)
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        if (plan.Length > 0)
        {
            ders.DegerlendirmePlani = DegerlendirmePlani.Serilestir(plan);
            ders.VizeAgirligi = DegerlendirmePlani.VizeAgirligi(plan);
        }
        _kurum.Db.SaveChanges();
        return ders;
    }

    private static int _gun;

    /// <summary>Türe göre bir sınav ve öğrenci puanları (100 üzerinden; null = girmedi).</summary>
    private void Sinav(Ders ders, SinavTuru tur, params decimal?[] puanlar)
    {
        var sinav = new Sinav
        {
            DersId = ders.Id, Ad = tur.ToString(), Tur = tur, Bicim = SinavBicimi.AcikBiten, SoruSayisi = 1,
            EnFazlaPuan = 100, SinavTarihi = new DateOnly(2026, 10, 1).AddDays(++_gun)
        };
        _kurum.Db.Sinavlar.Add(sinav);
        for (var i = 0; i < puanlar.Length; i++)
            _kurum.Db.SinavSonuclari.Add(new SinavSonucu
            {
                SinavId = sinav.Id, OgrenciId = _ogrenciler[i].Id,
                Katilim = puanlar[i] is null ? KatilimDurumu.Devamsiz : KatilimDurumu.Katildi,
                HamPuan = puanlar[i], FinalPuani = puanlar[i]
            });
        _kurum.Db.SaveChanges();
    }

    private async Task<DonemRaporDto> Rapor(Ders ders)
    {
        _kurum.Olarak(_kurum.CsOgretmeni);
        return await Donemler.KurAsync(ders.Id, default);
    }

    private static DonemOgrenciDto Ait(DonemRaporDto r, int i) => r.Ogrenciler.Single(s => s.OgrenciNo == $"70000000{i}");

    // ---------- Ağırlık toplamı ve adet ----------

    [Theory]
    [InlineData("Vize", 40, 1, "Final", 50, 1)]   // toplam 90
    [InlineData("Vize", 40, 1, "Final", 70, 1)]   // toplam 110
    [InlineData("Odev", 40, 0, "Final", 60, 1)]  // adet 0
    [InlineData("Odev", 40, 11, "Final", 60, 1)] // adet 11
    [InlineData("Vize", 40, 1, "Final", 60, 2)]   // final iki kez olmaz
    [InlineData("Butunleme", 40, 1, "Final", 60, 1)]    // bütünleme plana girmez
    public void Gecersiz_planlar_are_reddedilen(string t1, int w1, int n1, string t2, int w2, int n2) =>
        Assert.Throws<HataliIstekHatasi>(() => DegerlendirmePlani.Dogrula(
            [new(Enum.Parse<SinavTuru>(t1), w1, n1), new(Enum.Parse<SinavTuru>(t2), w2, n2)]));

    [Fact]
    public void Gecerli_plan_ile_sayilar_yuvarla_tetikler_boyunca_json()
    {
        var plan = DegerlendirmePlani.Dogrula([new(SinavTuru.Final, 40), new(SinavTuru.Vize, 30, 2), new(SinavTuru.Odev, 30, 3)]);
        Assert.Equal(100, plan.Sum(p => p.Agirlik));
        Assert.Equal([SinavTuru.Vize, SinavTuru.Odev, SinavTuru.Final], plan.Select(p => p.Tur)); // gösterim sırası
        Assert.Equal(plan, DegerlendirmePlani.Oku(DegerlendirmePlani.Serilestir(plan), 0));
    }

    // ---------- Aynı türden birden fazla sınav ----------

    [Fact]
    public async Task Ayni_tur_sinavlar_are_ortalamasi_ile_esit_agirlik()
    {
        // Vize ×2 %30, Ödev ×3 %20, Final %50. İki vize ve yalnız iki ödev yapıldı.
        var ders = Ders(new(SinavTuru.Vize, 30, 2), new(SinavTuru.Odev, 20, 3), new(SinavTuru.Final, 50));
        Sinav(ders, SinavTuru.Vize, 40, 60);
        Sinav(ders, SinavTuru.Vize, 80, null);   // 2. öğrenci 2. vizeye girmedi → 0
        Sinav(ders, SinavTuru.Odev, 90, 90);
        Sinav(ders, SinavTuru.Odev, 60, 30);
        Sinav(ders, SinavTuru.Final, 70, 70);

        var r = await Rapor(ders);

        Assert.Equal(60m, Ait(r, 0).Vize);        // (40 + 80) / 2
        Assert.Equal(30m, Ait(r, 1).Vize);        // (60 + 0) / 2
        Assert.Equal(50m, Ait(r, 0).Bilesenler!["Odev"]); // (90 + 60 + yapılmayan 0) / 3
        Assert.Equal(40m, Ait(r, 1).Bilesenler!["Odev"]); // (90 + 30 + 0) / 3
        Assert.Equal(63m, Ait(r, 0).Agirlikli);       // 18 + 10 + 35
        Assert.Equal(52m, Ait(r, 1).Agirlikli);       // 9 + 8 + 35
        Assert.Contains(r.Uyarilar, w => w.Contains("Planda 3 ödev var, 2 sınav girildi"));
        Assert.Equal([new PlanOgeDto("Vize", 30, 2), new PlanOgeDto("Odev", 20, 3), new PlanOgeDto("Final", 50, 1)], r.Ders.Plan);
    }

    [Fact]
    public async Task Daha_sinavlar_gore_planlanan_are_tum_ortalamasi()
    {
        var ders = Ders(new(SinavTuru.KisaSinav, 20), new(SinavTuru.Final, 80));
        Sinav(ders, SinavTuru.KisaSinav, 100);
        Sinav(ders, SinavTuru.KisaSinav, 50);
        Sinav(ders, SinavTuru.Final, 50);

        var r = await Rapor(ders);

        Assert.Equal(75m, Ait(r, 0).Bilesenler!["KisaSinav"]);
        Assert.Equal(55m, Ait(r, 0).Agirlikli);
        Assert.Contains(r.Uyarilar, w => w.Contains("hepsinin eşit ağırlıklı ortalaması"));
    }

    // ---------- Bütünleme, tek final, proje ağırlıklı, FF kuralları ----------

    [Fact]
    public async Task Butunleme_degistirir_yalniz_the_final()
    {
        var ders = Ders(new(SinavTuru.Vize, 40), new(SinavTuru.Final, 60));
        Sinav(ders, SinavTuru.Vize, 50, 50, 50);
        Sinav(ders, SinavTuru.Final, 30, 30, null);
        Sinav(ders, SinavTuru.Butunleme, 80, null, 70);

        var r = await Rapor(ders);

        Assert.Equal(("Butunleme", 68m), (Ait(r, 0).FinalKullanilan, Ait(r, 0).Agirlikli)); // 20 + 48; vize değişmez
        Assert.Equal(50m, Ait(r, 0).Vize);
        Assert.Equal(("Final", "FF"), (Ait(r, 1).FinalKullanilan, Ait(r, 1).Harf));   // final 30 < 50 alt sınır
        Assert.Equal(("Butunleme", 62m), (Ait(r, 2).FinalKullanilan, Ait(r, 2).Agirlikli)); // finale girmedi, bütünlemeyle
    }

    [Fact]
    public async Task Tek_final_ders()
    {
        var ders = Ders(new DegerlendirmeBileseni(SinavTuru.Final, 100));
        Sinav(ders, SinavTuru.Final, 85, null);

        var r = await Rapor(ders);

        Assert.Equal(85m, Ait(r, 0).Agirlikli);
        Assert.Equal((await _kurum.Kurallar.DersIcinAsync(ders.Id, default)).Harf(85), Ait(r, 0).Harf);
        Assert.Equal("FF", Ait(r, 1).Harf);  // devamsız (finale girmedi) → FF
        Assert.NotNull(Ait(r, 1).Not);
    }

    [Fact]
    public async Task Proje_agirlikli_ders()
    {
        var ders = Ders(new(SinavTuru.Proje, 60), new(SinavTuru.Final, 40));
        Sinav(ders, SinavTuru.Proje, 90, 90);
        Sinav(ders, SinavTuru.Final, 60, 40);

        var r = await Rapor(ders);

        Assert.Equal((78m, false), (Ait(r, 0).Agirlikli, Ait(r, 0).Harf == "FF"));
        Assert.Equal("FF", Ait(r, 1).Harf); // proje yüksek olsa da final alt sınırı (50) korunur
    }

    // ---------- Varsayılan plan ve dönem kilidi ----------

    [Fact]
    public async Task Yeni_ders_getirir_varsayilan_plan_den_kural_ayarla()
    {
        _kurum.TeknikKurallari.VarsayilanDegerlendirmePlani = DegerlendirmePlani.Serilestir([new(SinavTuru.Vize, 30), new(SinavTuru.Odev, 10, 2), new(SinavTuru.Final, 60)]);
        await _kurum.Db.SaveChangesAsync();
        _kurum.Olarak(_kurum.CsBaskani);

        var dto = await _kurum.Dersler.OlusturAsync(new DersIstegi
            { Kod = "PLN101", Ad = "Planlı", AkademikDonemId = _kurum.TeknikDonemi.Id, BolumId = _kurum.Cs.Id }, default);

        Assert.Equal([new PlanOgeDto("Vize", 30, 1), new PlanOgeDto("Odev", 10, 2), new PlanOgeDto("Final", 60, 1)], dto.Plan);
        Assert.Equal(30, dto.VizeAgirligi);
    }

    [Theory]
    [InlineData(DonemDurumu.Kapali)]
    [InlineData(DonemDurumu.Arsivlenen)]
    public async Task Plan_yapamaz_degisiklik_icinde_kapali_veya_arsivlenen_donem(DonemDurumu durum)
    {
        var ders = Ders(new(SinavTuru.Vize, 40), new(SinavTuru.Final, 60));
        _kurum.TeknikDonemi.Durum = durum;
        await _kurum.Db.SaveChangesAsync();
        _kurum.Olarak(_kurum.CsOgretmeni);

        await Assert.ThrowsAsync<CakismaHatasi>(() => _kurum.Dersler.DegerlendirmePlaniAyarlaAsync(ders.Id,
            new DegerlendirmePlanIstegi { Bilesenler = [new("Final", 100)] }, default));
        Assert.Equal(40, (await _kurum.Db.Dersler.AsNoTracking().SingleAsync(c => c.Id == ders.Id)).VizeAgirligi);
    }

    [Fact]
    public async Task Yalniz_sorumlu_ogretimElemani_degisiklikler_plan()
    {
        var ders = Ders();
        _kurum.Yardimci(ders, _kurum.CsOgretmen2);
        _kurum.Olarak(_kurum.CsOgretmen2);
        await Assert.ThrowsAsync<YasakHatasi>(() => _kurum.Dersler.DegerlendirmePlaniAyarlaAsync(ders.Id,
            new DegerlendirmePlanIstegi { Bilesenler = [new("Final", 100)] }, default));
        _kurum.Olarak(_kurum.CsBaskani); // bölüm başkanı dersi yönetir ama planı sorumlu öğretim elemanı belirler
        await Assert.ThrowsAsync<BulunamadiHatasi>(() => _kurum.Dersler.DegerlendirmePlaniAyarlaAsync(ders.Id,
            new DegerlendirmePlanIstegi { Bilesenler = [new("Final", 100)] }, default));
        _kurum.Olarak(_kurum.CsOgretmeni);
        var dto = await _kurum.Dersler.DegerlendirmePlaniAyarlaAsync(ders.Id,
            new DegerlendirmePlanIstegi { Bilesenler = [new("Vize", 30, 2), new("Final", 70)] }, default);
        Assert.Equal([new PlanOgeDto("Vize", 30, 2), new PlanOgeDto("Final", 70, 1)], dto.Plan);
    }

    // ---------- Eski dersler: geçişten sonra aynı not ----------

    /// <summary>Plan öncesi kural (3.2'den önceki TermGrade): vize × w + (bütünleme varsa bütünleme, yoksa final) × (100 − w).</summary>
    private static (decimal Agirlikli, string Harf) Once(decimal? vize, decimal? fin, decimal? mak, int w, NotlandirmaPolitikasi p)
    {
        var sayilan = mak ?? fin;
        var agirlikli = decimal.Round(((vize ?? 0) * w + (sayilan ?? 0) * (100 - w)) / 100, 2);
        var harf = sayilan is null || sayilan < p.EnAzFinalPuani ? p.Araliklar[^1].Harf : p.Harf(agirlikli);
        return (agirlikli, harf);
    }

    /// <summary>Migration'ın yazdığı jsonb (PostgreSQL anahtarları sıralar ve boşluk koyar).</summary>
    private static string GocurulenJson(int w) => w switch
    {
        <= 0 => """[{"tur": "Final", "sayi": 1, "agirlik": 100}]""",
        >= 100 => """[{"tur": "Vize", "sayi": 1, "agirlik": 100}]""",
        _ => $$"""[{"tur": "Vize", "sayi": 1, "agirlik": {{w}}}, {"tur": "Final", "sayi": 1, "agirlik": {{100 - w}}}]"""
    };

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(40)]
    [InlineData(60)]
    public async Task Eski_dersler_koru_their_donem_notlar(int w)
    {
        var politika = new NotlandirmaPolitikasi();
        Assert.Equal(DegerlendirmePlani.Eski(w), DegerlendirmePlani.Oku(GocurulenJson(w), w)); // SQL çıktısı = Legacy

        // Planı olmayan eski ders (migration öncesi) ile geçişte yazılan plan aynı dönem notunu vermeli.
        decimal?[] vize = [70, 80, null, 40], fin = [65, null, 80, 30], mak = [null, null, null, 75];
        var once = Ders();
        once.VizeAgirligi = w;
        var sonra = Ders();
        sonra.VizeAgirligi = w;
        sonra.DegerlendirmePlani = GocurulenJson(w);
        await _kurum.Db.SaveChangesAsync();
        foreach (var c in new[] { once, sonra })
        {
            Sinav(c, SinavTuru.Vize, vize);
            Sinav(c, SinavTuru.Final, fin);
            Sinav(c, SinavTuru.Butunleme, mak);
        }

        var a = await Rapor(once);
        var b = await Rapor(sonra);
        for (var i = 0; i < 4; i++)
        {
            var beklenen = Once(vize[i], fin[i], mak[i], w, politika);
            Assert.Equal(beklenen, (Ait(a, i).Agirlikli, Ait(a, i).Harf));
            Assert.Equal(beklenen, (Ait(b, i).Agirlikli, Ait(b, i).Harf));
        }
    }
}
