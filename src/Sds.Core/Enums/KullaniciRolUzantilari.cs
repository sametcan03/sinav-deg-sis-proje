namespace Sds.Core.Enums;

public static class KullaniciRolUzantilari
{
    public static string[] AdlaraDonustur(this KullaniciRolleri roller) =>
        Enum.GetValues<KullaniciRolleri>()
            .Where(r => r != KullaniciRolleri.Yok && roller.HasFlag(r))
            .Select(r => r.ToString())
            .ToArray();
}
