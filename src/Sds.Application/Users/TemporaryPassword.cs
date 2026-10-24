using System.Security.Cryptography;

namespace Sds.Application.Users;

public static class TemporaryPassword
{
    // Karışan karakterler (0/O, 1/l/I) bilerek yok.
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz";
    private const string Digits = "23456789";
    private const string All = Letters + Digits;

    public static string Generate(int length = 14)
    {
        var chars = new char[length];
        chars[0] = Pick(Letters);
        chars[1] = Pick(Digits);
        for (var i = 2; i < length; i++) chars[i] = Pick(All);
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);
    }

    private static char Pick(string alphabet) => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
}
