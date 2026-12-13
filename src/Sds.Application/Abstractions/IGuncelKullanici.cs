using Sds.Core.Enums;

namespace Sds.Application.Abstractions;

/// <summary>İsteği yapan kullanıcı (token'dan okunur). Giriş yapılmamışsa alanlar boştur.</summary>
public interface IGuncelKullanici
{
    Guid? KullaniciId { get; }
    string? Eposta { get; }
    string? TamAd { get; }
    KullaniciRolleri Roller { get; }
    bool SifreDegistirmesiGerekir { get; }
    string? IpAdresi { get; }
}
