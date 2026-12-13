using Sds.Application.Grading;

namespace Sds.Application.Tests;

public class NotlandirmaPolitikaTestleri
{
    private readonly NotlandirmaPolitikasi _politika = new();

    [Theory]
    [InlineData(100, "AA")]
    [InlineData(90, "AA")]
    [InlineData(89.5, "AA")] // tam sayıya yukarı yuvarlanır
    [InlineData(89.49, "BA")]
    [InlineData(85, "BA")]
    [InlineData(80, "BB")]
    [InlineData(75, "CB")]
    [InlineData(70, "CC")]
    [InlineData(60, "DC")]
    [InlineData(59.5, "DC")]
    [InlineData(50, "DD")]
    [InlineData(49.5, "DD")]
    [InlineData(49.4, "FD")]
    [InlineData(40, "FD")]
    [InlineData(39.9, "FD")] // 40'a yuvarlanır
    [InlineData(39.4, "FF")]
    [InlineData(0, "FF")]
    public void Harf_kullanir_varsayilan_araliklar_ile_yuvarlama(decimal puan, string beklenen) =>
        Assert.Equal(beklenen, _politika.Harf(puan));

    [Theory]
    [InlineData(45, 50, "AA")] // 50 üzerinden 45 = 100 üzerinden 90
    [InlineData(24, 50, "FD")] // 48
    [InlineData(30, 40, "CB")] // 75
    public void Harf_olcekler_icin_100(decimal puan, decimal enFazla, string beklenen) =>
        Assert.Equal(beklenen, _politika.Harf(puan, enFazla));

    [Fact]
    public void Harf_ile_enFazla_100_mi_olceksiz() =>
        Assert.Equal(_politika.Harf(72), _politika.Harf(72, 100));

    [Theory]
    [InlineData("AA", true)]
    [InlineData("DC", true)]
    [InlineData("DD", true)]
    [InlineData("FD", false)]
    [InlineData("FF", false)]
    [InlineData("XX", false)]
    public void Gecen_harf_mi_Dd_veya_dahaIyi(string harf, bool gecen) =>
        Assert.Equal(gecen, _politika.GecenHarfMi(harf));

    [Fact]
    public void Ozel_araliklar_degistir_varsayilanlar_ve_are_sirali()
    {
        var politika = new NotlandirmaPolitikasi
        {
            GecenHarf = "G",
            HarfNotlari = [new("K", 0, 0), new("P", 85, 4), new("G", 60, 2)]
        };

        Assert.Equal(["P", "G", "K"], politika.Araliklar.Select(b => b.Harf));
        Assert.Equal("P", politika.Harf(90));
        Assert.Equal("G", politika.Harf(60));
        Assert.Equal("K", politika.Harf(59));
        Assert.True(politika.GecenHarfMi("G"));
        Assert.False(politika.GecenHarfMi("K"));
    }
}
