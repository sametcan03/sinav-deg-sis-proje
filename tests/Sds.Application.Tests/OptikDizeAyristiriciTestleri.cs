using Sds.Application.OpticalTemplates;
using Sds.Core.Entities;

namespace Sds.Application.Tests;

public class OptikDizeAyristiriciTestleri
{
    // no: 1-9, ad: 10-19, kitapçık: 20, cevaplar: 21'den itibaren
    private static readonly OptikSablon Sablon = new()
    {
        OgrenciNoBaslatma = 1, OgrenciNoBitis = 9,
        TamAdBaslatmasi = 10, TamAdBitisi = 19,
        KitapcikBaslatmasi = 20, KitapcikBitisi = 20,
        CevaplarBaslatmasi = 21,
        SecenekSayisi = 5, BosIsaret = " ", CokluIsaret = "*"
    };

    private static string Dize(string no, string ad, string kitapcik, string cevaplar) =>
        no.PadRight(9) + ad.PadRight(10) + kitapcik + cevaplar;

    [Fact]
    public void Okur_alanlar_ile_sablon_konumlar()
    {
        var p = OptikDizeAyristiricisi.Ayristir(Sablon, Dize("203301012", "ALI  VELI", "b", "ABCDE"), 5);

        Assert.Equal("203301012", p.OgrenciNo);
        Assert.Equal("ALI VELI", p.TamAd); // fazla boşluk tek boşluğa iner
        Assert.Equal("B", p.Kitapcik);
        Assert.Equal("ABCDE", p.Cevaplar);
        Assert.Empty(p.Uyarilar);
    }

    [Fact]
    public void Siniflandirir_bos_coklu_ve_gecersiz_isaretler()
    {
        var p = OptikDizeAyristiricisi.Ayristir(Sablon, Dize("1", "X", "A", "A C*Fe"), 6);

        Assert.Equal("A-C*?E", p.Cevaplar); // F 5 şıkta yok; küçük harf büyütülür
        Assert.Equal(1, p.BosSayi);
        Assert.Equal(1, p.CokluSayi);
        Assert.Equal(1, p.GecersizSayi);
        Assert.Contains(p.Uyarilar, w => w.Contains("tanınmayan"));
    }

    [Fact]
    public void Kisa_dize_sayilar_eksik_cevaplar_olarak_bos()
    {
        var p = OptikDizeAyristiricisi.Ayristir(Sablon, Dize("1", "X", "A", "AB"), 4);

        Assert.Equal("AB--", p.Cevaplar);
        Assert.Equal(2, p.BosSayi);
        Assert.Contains(p.Uyarilar, w => w.StartsWith("Satır kısa"));
    }

    [Fact]
    public void Bos_kitapcik_ve_ogrenci_numara_are_bildirilen()
    {
        var p = OptikDizeAyristiricisi.Ayristir(Sablon, Dize("", "X", " ", "A"), 1);

        Assert.Null(p.Kitapcik);
        Assert.Contains(p.Uyarilar, w => w.Contains("numarası boş"));
    }

    [Fact]
    public void Sondaki_dize_kirilmalar_are_yoksayilan()
    {
        var p = OptikDizeAyristiricisi.Ayristir(Sablon, Dize("1", "X", "A", "AB") + "\r\n", 2);

        Assert.Equal("AB", p.Cevaplar);
        Assert.Empty(p.Uyarilar);
    }
}
