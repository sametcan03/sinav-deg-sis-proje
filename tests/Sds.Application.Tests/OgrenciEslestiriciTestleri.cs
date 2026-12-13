using Sds.Application.Grading;

namespace Sds.Application.Tests;

public class OgrenciEslestiriciTestleri
{
    private static readonly OgrenciEslestiricisi.Aday Ayse = new(Guid.NewGuid(), "203301012", "Ayşe Yılmaz");
    private static readonly OgrenciEslestiricisi.Aday Mehmet = new(Guid.NewGuid(), "203301047", "Mehmet Kaya");
    private static readonly OgrenciEslestiricisi.Aday[] Liste = [Ayse, Mehmet];

    [Fact]
    public void Tam_numara_ve_ad_eslestir_ile_tam_puan()
    {
        var m = OgrenciEslestiricisi.Oner("203301012", "AYSE YILMAZ", Liste);

        Assert.NotNull(m);
        Assert.Equal(Ayse, m.Value.Ogrenci);
        Assert.Equal(1.0, m.Value.Puan, 3);
    }

    [Fact]
    public void Bir_yanlisOkunan_rakam_hala_eslesmeler_zaman_ad_uyusur()
    {
        var m = OgrenciEslestiricisi.Oner("203301072", "AYSE YILMAZ", Liste);

        Assert.Equal(Ayse, m?.Ogrenci);
        Assert.True(m!.Value.Puan < 1.0);
    }

    [Fact]
    public void Okunamayan_ad_dayanir_uzerinde_numara()
    {
        var m = OgrenciEslestiricisi.Oner("203301047", "", Liste);

        Assert.Equal(Mehmet, m?.Ogrenci);
    }

    [Fact]
    public void Ilgisiz_kayit_mi_degil_eslesen()
    {
        Assert.Null(OgrenciEslestiricisi.Oner("999999999", "ZEYNEP DEMIR", Liste));
    }

    [Fact]
    public void Numara_ait_farkli_uzunluk_does_degil_sayi()
    {
        var m = OgrenciEslestiricisi.Oner("20330101", "", Liste);

        Assert.Null(m);
    }

    [Fact]
    public void EnIyi_aday_kazanir()
    {
        // Numara Mehmet'e bir hane yakın, ad Ayşe'ninki: ad ağırlığı daha yüksek.
        var m = OgrenciEslestiricisi.Oner("203301042", "AYSE YILMAZ", Liste);

        Assert.Equal(Ayse, m?.Ogrenci);
    }
}
