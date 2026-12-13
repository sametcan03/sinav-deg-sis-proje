using Sds.Application.Auth;
using Sds.Application.Users;

namespace Sds.Application.Tests;

/// <summary>Şifre kuralı: en az 12 karakter, büyük harf, rakam ve özel karakter; geçici şifreler de kurala uyar.</summary>
public class SifrePolitikaTestleri
{
    [Theory]
    [InlineData("Kisa1.", "en az 12 karakter")]
    [InlineData("kucukharf123.", "büyük harf")]
    [InlineData("RakamYokSifre.", "rakam")]
    [InlineData("OzelKarakter123", "özel karakter")]
    public void Eksik_kural_mi_bildirilen(string sifre, string beklenen)
    {
        Assert.False(SifrePolitikasi.GecerliMi(sifre, out var hata));
        Assert.Contains(beklenen, hata);
    }

    [Theory]
    [InlineData("GuvenliSifre12.")]
    [InlineData("Çok-Güçlü-Şifre-2026!")]
    public void Gecerli_sifre_gecer(string sifre) => Assert.True(SifrePolitikasi.GecerliMi(sifre, out _));

    [Fact]
    public void Gecici_sifreler_karsila_the_politika()
    {
        for (var i = 0; i < 200; i++)
        {
            var p = GeciciSifre.Uret();
            Assert.True(SifrePolitikasi.GecerliMi(p, out var hata), $"{p}: {hata}");
        }
    }
}
