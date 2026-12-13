using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 3.2 Dersin değerlendirme planı: bileşen ağırlıkları, bütünlemenin finalin yerine geçmesi,
/// tek finalli ve proje ağırlıklı dersler; dönem notu plana göre hesaplanır.
/// </summary>
public class DegerlendirmePlanTestleri
{
    private readonly NotlandirmaPolitikasi _politika = new();
    private readonly TestKurumu _kurum = new();

    private static Dictionary<SinavTuru, decimal?> Puanlar(params (SinavTuru Tur, decimal? Puan)[] s) =>
        s.ToDictionary(x => x.Tur, x => x.Puan);

    private static DegerlendirmePlanIstegi Istek(params (string Tur, int Agirlik)[] c) =>
        new() { Bilesenler = c.Select(x => new PlanOgeDto(x.Tur, x.Agirlik)).ToList() };

    [Fact]
    public void Bilesenler_are_agirlikli_ile_plan()
    {
        var plan = DegerlendirmePlani.Dogrula([new(SinavTuru.Vize, 30), new(SinavTuru.Odev, 10), new(SinavTuru.Proje, 20), new(SinavTuru.Final, 40)]);
        var r = DonemNotu.Hesapla(plan, Puanlar((SinavTuru.Vize, 50), (SinavTuru.Odev, 100), (SinavTuru.Proje, 80), (SinavTuru.Final, 70)), _politika);

        Assert.Equal(69m, r.Agirlikli); // 15 + 10 + 16 + 28
        Assert.Equal("Final", r.Kullanilan);
    }

    [Fact]
    public void Butunleme_degistirir_final_icinde_plan()
    {
        var plan = DegerlendirmePlani.Dogrula([new(SinavTuru.Proje, 50), new(SinavTuru.Final, 50)]);
        var r = DonemNotu.Hesapla(plan, Puanlar((SinavTuru.Proje, 80), (SinavTuru.Final, 20), (SinavTuru.Butunleme, 60)), _politika);

        Assert.Equal("Butunleme", r.Kullanilan);
        Assert.Equal(70m, r.Agirlikli);
        Assert.Null(r.Not);
    }

    [Fact]
    public void Tek_final_ders_kullanir_final_yalniz()
    {
        var plan = DegerlendirmePlani.Dogrula([new(SinavTuru.Final, 100)]);
        var r = DonemNotu.Hesapla(plan, Puanlar((SinavTuru.Vize, 0), (SinavTuru.Final, 85)), _politika);

        Assert.Equal(85m, r.Agirlikli);
        Assert.Equal(_politika.Harf(85), r.Harf);
    }

    [Fact]
    public void Proje_yalniz_ders_var_yok_final_kural()
    {
        var plan = DegerlendirmePlani.Dogrula([new(SinavTuru.Proje, 70), new(SinavTuru.Odev, 30)]);
        var r = DonemNotu.Hesapla(plan, Puanlar((SinavTuru.Proje, 90), (SinavTuru.Odev, 60)), _politika);

        Assert.Equal(81m, r.Agirlikli);
        Assert.Null(r.Not);
        Assert.Equal(_politika.Harf(81), r.Harf);
    }

    [Fact]
    public void Final_kurallar_hala_uygula_ile_plan()
    {
        var plan = DegerlendirmePlani.Dogrula([new(SinavTuru.Proje, 60), new(SinavTuru.Final, 40)]);
        var devamsiz = DonemNotu.Hesapla(plan, Puanlar((SinavTuru.Proje, 100)), _politika);
        Assert.Equal(_politika.Araliklar[^1].Harf, devamsiz.Harf);
        Assert.NotNull(devamsiz.Not);
    }

    [Fact]
    public void Varsayilan_plan_mi_vize_ve_final()
    {
        var plan = DegerlendirmePlani.Oku(null, 40);
        Assert.Equal([new(SinavTuru.Vize, 40), new(SinavTuru.Final, 60)], plan);
        Assert.Equal([new DegerlendirmeBileseni(SinavTuru.Final, 100)], DegerlendirmePlani.Oku(null, 0));
    }

    [Theory]
    [InlineData("Vize", 40, "Final", 50)]   // toplam 90
    [InlineData("Butunleme", 40, "Final", 60)]    // bütünleme plana girmez
    [InlineData("Final", 50, "Final", 50)]     // tekrar
    public void Gecersiz_planlar_are_reddedilen(string t1, int w1, string t2, int w2) =>
        Assert.Throws<HataliIstekHatasi>(() => DegerlendirmePlani.Dogrula(
            [new(Enum.Parse<SinavTuru>(t1), w1), new(Enum.Parse<SinavTuru>(t2), w2)]));

    [Fact]
    public async Task Sorumlu_kumeler_plan_ve_it_yuvarla_tetikler()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _kurum.Olarak(_kurum.CsOgretmeni);

        var dto = await _kurum.Dersler.DegerlendirmePlaniAyarlaAsync(ders.Id, Istek(("Final", 60), ("Proje", 40), ("KisaSinav", 0)), default);

        Assert.Equal([new PlanOgeDto("Proje", 40), new PlanOgeDto("Final", 60)], dto.Plan);
        Assert.Equal(0, dto.VizeAgirligi);
        Assert.NotNull((await _kurum.Db.Dersler.AsNoTracking().FirstAsync(c => c.Id == ders.Id)).DegerlendirmePlani);
    }

    [Fact]
    public async Task Yardimci_ve_kapali_donem_yapamaz_degisiklik_plan()
    {
        var ders = _kurum.Ders(_kurum.Cs, null, _kurum.CsOgretmeni);
        _kurum.Olarak(_kurum.CsOgretmeni);
        await _kurum.Dersler.YardimciEkleAsync(ders.Id, _kurum.CsOgretmen2.Id, default);

        _kurum.Olarak(_kurum.CsOgretmen2);
        await Assert.ThrowsAsync<YasakHatasi>(() =>
            _kurum.Dersler.DegerlendirmePlaniAyarlaAsync(ders.Id, Istek(("Final", 100)), default));

        _kurum.TeknikDonemi.Durum = DonemDurumu.Kapali;
        await _kurum.Db.SaveChangesAsync();
        _kurum.Olarak(_kurum.CsOgretmeni);
        await Assert.ThrowsAsync<CakismaHatasi>(() =>
            _kurum.Dersler.DegerlendirmePlaniAyarlaAsync(ders.Id, Istek(("Final", 100)), default));
    }
}
