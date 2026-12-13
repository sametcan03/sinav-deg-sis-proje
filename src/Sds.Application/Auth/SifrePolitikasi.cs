namespace Sds.Application.Auth;

/// <summary>
/// Şifre kuralı: en az 12 karakter, en az bir büyük harf, bir rakam ve bir özel karakter (harf/rakam olmayan, boşluk
/// dışı). Web'deki anlık kontrol (<c>password-strength.js</c>) aynı kuralları uygular.
/// </summary>
public static class SifrePolitikasi
{
    public const int EnAzUzunluk = 12;
    public const int EnFazlaUzunluk = 128;

    public static bool OzelMi(char c) => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c);

    /// <summary>Eksik kurallar (boşsa şifre geçerli).</summary>
    public static List<string> Eksik(string sifre)
    {
        var eksik = new List<string>();
        if (sifre.Length < EnAzUzunluk) eksik.Add($"en az {EnAzUzunluk} karakter");
        if (!sifre.Any(char.IsUpper)) eksik.Add("en az bir büyük harf");
        if (!sifre.Any(char.IsDigit)) eksik.Add("en az bir rakam");
        if (!sifre.Any(OzelMi)) eksik.Add("en az bir özel karakter (ör. . ! @ # * -)");
        return eksik;
    }

    public static bool GecerliMi(string sifre, out string hata)
    {
        if (sifre.Length > EnFazlaUzunluk)
        {
            hata = $"Şifre en fazla {EnFazlaUzunluk} karakter olabilir.";
            return false;
        }
        var eksik = Eksik(sifre);
        hata = eksik.Count == 0 ? string.Empty : "Şifrede eksik: " + string.Join(", ", eksik) + ".";
        return eksik.Count == 0;
    }
}
