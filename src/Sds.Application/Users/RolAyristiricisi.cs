using Sds.Application.Common;
using Sds.Core.Enums;

namespace Sds.Application.Users;

internal static class RolAyristiricisi
{
    public static KullaniciRolleri Ayristir(IEnumerable<string> adlar)
    {
        var roller = KullaniciRolleri.Yok;
        foreach (var ad in adlar)
        {
            if (!Enum.TryParse<KullaniciRolleri>(ad.Trim(), ignoreCase: true, out var rol)
                || rol == KullaniciRolleri.Yok
                || !Enum.IsDefined(rol))
                throw new HataliIstekHatasi($"Geçersiz rol: {ad}");
            roller |= rol;
        }

        if (roller == KullaniciRolleri.Yok)
            throw new HataliIstekHatasi("En az bir rol seçilmeli.");
        return roller;
    }
}
