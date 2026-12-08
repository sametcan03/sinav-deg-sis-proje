using Sds.Application.Auth;
using Sds.Application.Users;

namespace Sds.Application.Tests;

/// <summary>Şifre kuralı: en az 12 karakter, büyük harf, rakam ve özel karakter; geçici şifreler de kurala uyar.</summary>
public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Kisa1.", "en az 12 karakter")]
    [InlineData("kucukharf123.", "büyük harf")]
    [InlineData("RakamYokSifre.", "rakam")]
    [InlineData("OzelKarakter123", "özel karakter")]
    public void Missing_rule_is_reported(string password, string expected)
    {
        Assert.False(PasswordPolicy.IsValid(password, out var error));
        Assert.Contains(expected, error);
    }

    [Theory]
    [InlineData("GuvenliSifre12.")]
    [InlineData("Çok-Güçlü-Şifre-2026!")]
    public void Valid_password_passes(string password) => Assert.True(PasswordPolicy.IsValid(password, out _));

    [Fact]
    public void Temporary_passwords_satisfy_the_policy()
    {
        for (var i = 0; i < 200; i++)
        {
            var p = TemporaryPassword.Generate();
            Assert.True(PasswordPolicy.IsValid(p, out var error), $"{p}: {error}");
        }
    }
}
