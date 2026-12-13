using System.Security.Cryptography;

namespace Sds.Application.Users;

public static class GeciciSifre
{
    // Karışan karakterler (0/O, 1/l/I) bilerek yok.
    private const string Ust = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Harfler = Ust + "abcdefghijkmnpqrstuvwxyz";
    private const string Rakamlar = "23456789";
    // Şifre kuralı özel karakter ister; kabukta ve JSON'da sorun çıkarmayanlar.
    private const string Ozeller = ".-_*@#+=";
    private const string Tum = Harfler + Rakamlar;

    public static string Uret(int uzunluk = 14)
    {
        var karakterler = new char[uzunluk];
        karakterler[0] = Sec(Ust);
        karakterler[1] = Sec(Rakamlar);
        karakterler[2] = Sec(Ozeller);
        for (var i = 3; i < uzunluk; i++) karakterler[i] = Sec(Tum);
        RandomNumberGenerator.Shuffle(karakterler.AsSpan());
        return new string(karakterler);
    }

    private static char Sec(string alfabe) => alfabe[RandomNumberGenerator.GetInt32(alfabe.Length)];
}
