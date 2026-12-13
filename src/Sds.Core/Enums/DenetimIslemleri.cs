namespace Sds.Core.Enums;

public static class DenetimIslemleri
{
    public const string Olusturma = "Create";
    public const string Guncelleme = "Update";
    public const string Silme = "Delete";
    public const string ZorSilme = "HardDelete";
    public const string Giris = "Login";
    public const string GirisBasarisiz = "LoginFailed";
    public const string Disaaktarma = "Export";
    public const string Kilitleme = "Lock";
    public const string KilidiAcma = "Unlock";
    public const string Arsiv = "Archive";

    /// <summary>Beklenmeyen uygulama hatası (Dekanlık izler).</summary>
    public const string Hata = "Error";
}
