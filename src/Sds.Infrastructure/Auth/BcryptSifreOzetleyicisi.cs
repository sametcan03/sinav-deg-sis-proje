using Sds.Application.Abstractions;

namespace Sds.Infrastructure.Auth;

public sealed class BcryptSifreOzetleyicisi : ISifreOzetleyicisi
{
    private const int IsEtkeni = 12;

    public string SahteKarma { get; } =
        BCrypt.Net.BCrypt.EnhancedHashPassword(Guid.NewGuid().ToString(), IsEtkeni);

    public string Karma(string sifre) =>
        BCrypt.Net.BCrypt.EnhancedHashPassword(sifre, IsEtkeni);

    public bool Denetle(string sifre, string karma)
    {
        try
        {
            return BCrypt.Net.BCrypt.EnhancedVerify(sifre, karma);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}
