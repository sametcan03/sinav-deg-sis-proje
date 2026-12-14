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

    /// <summary>
    /// Kurulum sorumlusu (Seed:AdminEmail, Auth:SystemAdmins): Dekanlık yetkisiyle tüm fakülteleri görür ve
    /// seçtiği fakültenin Dekanlık işlerini yapar. Diğer Dekanlık hesapları yalnız kendi fakültesindedir.
    /// </summary>
    bool TumFakultelerMi => false;

    /// <summary>Kurulum sorumlusunun yönetmek için seçtiği fakülte (yoksa kendi fakültesi).</summary>
    Guid? SeciliFakulteId => null;
}
