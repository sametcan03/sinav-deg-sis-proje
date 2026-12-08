namespace Sds.Application.Auth;

/// <summary>
/// Şifre kuralı: en az 12 karakter, en az bir büyük harf, bir rakam ve bir özel karakter (harf/rakam olmayan, boşluk
/// dışı). Web'deki anlık kontrol (<c>password-strength.js</c>) aynı kuralları uygular.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 12;
    public const int MaxLength = 128;

    public static bool IsSpecial(char c) => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c);

    /// <summary>Eksik kurallar (boşsa şifre geçerli).</summary>
    public static List<string> Missing(string password)
    {
        var missing = new List<string>();
        if (password.Length < MinLength) missing.Add($"en az {MinLength} karakter");
        if (!password.Any(char.IsUpper)) missing.Add("en az bir büyük harf");
        if (!password.Any(char.IsDigit)) missing.Add("en az bir rakam");
        if (!password.Any(IsSpecial)) missing.Add("en az bir özel karakter (ör. . ! @ # * -)");
        return missing;
    }

    public static bool IsValid(string password, out string error)
    {
        if (password.Length > MaxLength)
        {
            error = $"Şifre en fazla {MaxLength} karakter olabilir.";
            return false;
        }
        var missing = Missing(password);
        error = missing.Count == 0 ? string.Empty : "Şifrede eksik: " + string.Join(", ", missing) + ".";
        return missing.Count == 0;
    }
}
