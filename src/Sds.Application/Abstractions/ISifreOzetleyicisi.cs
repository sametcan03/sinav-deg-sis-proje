namespace Sds.Application.Abstractions;

public interface ISifreOzetleyicisi
{
    string Karma(string sifre);
    bool Denetle(string sifre, string karma);

    /// <summary>Kullanıcı yokken de aynı sürede doğrulama yapmak için (zamanlama saldırısını azaltır).</summary>
    string SahteKarma { get; }
}
