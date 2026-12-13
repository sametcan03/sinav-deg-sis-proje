using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Application.Common;

/// <summary>
/// Servis seviyesinde yetki kontrolü. Controller'daki [Authorize] politikalarına ek olarak
/// iş katmanı da kendini korur; servis başka bir yerden çağrılsa bile kural atlanamaz.
/// </summary>
public static class GuncelKullaniciDenetimleri
{
    public static void RollerdenBiriOlmali(this IGuncelKullanici kullanici, KullaniciRolleri izinli)
    {
        if ((kullanici.Roller & izinli) == 0)
            throw new YasakHatasi();
    }
}
