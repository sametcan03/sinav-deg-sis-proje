using System.Security.Cryptography;

namespace Sds.Application.Users;

public static class TemporaryPassword
{
    // Karışan karakterler (0/O, 1/l/I) bilerek yok.
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Letters = Upper + "abcdefghijkmnpqrstuvwxyz";
    private const string Digits = "23456789";
    // Şifre kuralı özel karakter ister; kabukta ve JSON'da sorun çıkarmayanlar.
    private const string Specials = ".-_*@#+=";
    private const string All = Letters + Digits;

    public static string Generate(int length = 14)
    {
        var chars = new char[length];
        chars[0] = Pick(Upper);
        chars[1] = Pick(Digits);
        chars[2] = Pick(Specials);
        for (var i = 3; i < length; i++) chars[i] = Pick(All);
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }

    private static char Pick(string alphabet) => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
}
