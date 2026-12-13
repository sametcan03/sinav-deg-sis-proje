using Sds.Application.Grading;
using Sds.Core.Entities;

namespace Sds.Application.Tests;

public class SoruSkorlarTestleri
{
    private static List<SinavSorusu> Sorular(params decimal[] skorlar) =>
        skorlar.Select((p, i) => new SinavSorusu { Numara = i + 1, EnFazlaSkorlar = p }).ToList();

    [Fact]
    public void Dinamik_dagilim_bolmeler_enFazla_puan_esit()
    {
        var sinav = new Sinav { EnFazlaPuan = 100, SkorlarDagitmaDinamik = true };

        var skorlar = NotlandirmaServisi.SoruSkorlari(sinav, Sorular(0, 0, 0, 0), []);

        Assert.All(skorlar.Values, p => Assert.Equal(25m, p));
    }

    [Fact]
    public void Dinamik_dagilim_verir_iptal_skorlar_icin_kalan_sorular()
    {
        var sinav = new Sinav { EnFazlaPuan = 100, SkorlarDagitmaDinamik = true };

        var skorlar = NotlandirmaServisi.SoruSkorlari(sinav, Sorular(0, 0, 0, 0, 0), [2]);

        Assert.Equal(0m, skorlar[2]);
        Assert.All(skorlar.Where(p => p.Key != 2), p => Assert.Equal(25m, p.Value));
        Assert.Equal(100m, skorlar.Values.Sum());
    }

    [Fact]
    public void Sabit_skorlar_are_korunan_bile_zaman_iptal()
    {
        var sinav = new Sinav { EnFazlaPuan = 100, SkorlarDagitmaDinamik = false };

        var skorlar = NotlandirmaServisi.SoruSkorlari(sinav, Sorular(10, 20, 30, 40), [3]);

        Assert.Equal([10m, 20m, 30m, 40m], skorlar.OrderBy(p => p.Key).Select(p => p.Value));
    }

    [Fact]
    public void Tum_sorular_iptal_duser_geri_icin_esit_bol()
    {
        var sinav = new Sinav { EnFazlaPuan = 60, SkorlarDagitmaDinamik = true };

        var skorlar = NotlandirmaServisi.SoruSkorlari(sinav, Sorular(0, 0, 0), [1, 2, 3]);

        Assert.All(skorlar.Values, p => Assert.Equal(20m, p));
    }

    [Fact]
    public void Iptal_sorular_are_oku_den_her_kitapcik_ile_soru_numara()
    {
        var a = new KitapcikAnahtari("A", ["A", "", "C"], [1, 2, 3]);
        var b = new KitapcikAnahtari("B", ["C", "A", "B"], [3, 1, 2]);
        var c = new KitapcikAnahtari("C", ["", "A", "B"], [3, 1, 2]);

        Assert.Equal([2], NotlandirmaServisi.IptalSorular([a, b]));
        Assert.Equal([2, 3], NotlandirmaServisi.IptalSorular([a, c]).Order());
    }

    [Fact]
    public void Kitapcik_anahtar_haritalar_konumlar_icin_soru_numaralar()
    {
        var b = new KitapcikAnahtari("B", ["C", "A", "D", "B"], [3, 1, 4, 2]);

        var soruya = b.SoruyaGoreDogru();

        Assert.Equal("A", soruya[1]);
        Assert.Equal("B", soruya[2]);
        Assert.Equal("C", soruya[3]);
        Assert.Equal("D", soruya[4]);
    }

    [Fact]
    public void Kitapcik_harfler_izle_kitapcik_sayi() =>
        Assert.Equal(["A", "B", "C"], NotlandirmaServisi.Kitapciklar(new Sinav { KitapcikSayisi = 3 }));
}
