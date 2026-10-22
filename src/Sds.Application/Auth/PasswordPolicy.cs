namespace Sds.Application.Auth;

public static class PasswordPolicy
{
    public const int MinLength = 12;
    public const int MaxLength = 128;

    public static bool IsValid(string password, out string error)
    {
        if (password.Length < MinLength)
        {
            error = $"Şifre en az {MinLength} karakter olmalı.";
            return false;
        }
        if (password.Length > MaxLength)
        {
            error = $"Şifre en fazla {MaxLength} karakter olabilir.";
            return false;
        }
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
        {
            error = "Şifre en az bir harf ve bir rakam içermeli.";
            return false;
        }
        error = string.Empty;
        return true;
    }
}
