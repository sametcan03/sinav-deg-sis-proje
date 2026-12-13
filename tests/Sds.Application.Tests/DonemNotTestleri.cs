using Sds.Application.Grading;
using Sds.Application.Reports;

namespace Sds.Application.Tests;

public class DonemNotTestleri
{
    private readonly NotlandirmaPolitikasi _politika = new();

    [Fact]
    public void Agirlikli_puan_kullanir_vize_agirlik()
    {
        var r = DonemNotu.Hesapla(40, 70, null, 40, _politika);

        Assert.Equal(58m, r.Agirlikli); // 40 × 0,4 + 70 × 0,6
        Assert.Equal("Final", r.Kullanilan);
        Assert.Equal("DD", r.Harf);
        Assert.Null(r.Not);
    }

    [Fact]
    public void Butunleme_degistirir_final()
    {
        var r = DonemNotu.Hesapla(40, 30, 80, 40, _politika);

        Assert.Equal("Butunleme", r.Kullanilan);
        Assert.Equal(80m, r.Final);
        Assert.Equal(64m, r.Agirlikli);
        Assert.Equal("DC", r.Harf);
    }

    [Fact]
    public void Final_altinda_enAz_mi_Ff_bakmaksizin_ait_ortalama()
    {
        var r = DonemNotu.Hesapla(100, 49, null, 40, _politika);

        Assert.Equal("FF", r.Harf);
        Assert.NotNull(r.Not);
    }

    [Fact]
    public void Final_tam_icinde_enAz_gecer_the_esik()
    {
        var r = DonemNotu.Hesapla(50, 50, null, 40, _politika);

        Assert.Equal("DD", r.Harf);
    }

    [Fact]
    public void Eksik_final_ve_butunleme_mi_Ff()
    {
        var r = DonemNotu.Hesapla(90, null, null, 40, _politika);

        Assert.Null(r.Kullanilan);
        Assert.Equal("FF", r.Harf);
        Assert.Equal(36m, r.Agirlikli);
    }

    [Fact]
    public void Eksik_vize_sayilar_olarak_sifir()
    {
        var r = DonemNotu.Hesapla(null, 100, null, 40, _politika);

        Assert.Equal(60m, r.Agirlikli);
        Assert.Equal("DC", r.Harf);
    }

    [Fact]
    public void Agirlikli_puan_turlar_yukari_icin_harf_sinir()
    {
        var r = DonemNotu.Hesapla(89.5m, 89.5m, null, 40, _politika);

        Assert.Equal(89.5m, r.Agirlikli);
        Assert.Equal("AA", r.Harf);
    }

    [Fact]
    public void Ozel_enAz_final_puan_mi_uyulan()
    {
        var politika = new NotlandirmaPolitikasi { EnAzFinalPuani = 40 };

        Assert.Equal("DD", DonemNotu.Hesapla(70, 45, null, 40, politika).Harf); // 55
        Assert.Equal("FF", DonemNotu.Hesapla(70, 39, null, 40, politika).Harf);
    }
}
