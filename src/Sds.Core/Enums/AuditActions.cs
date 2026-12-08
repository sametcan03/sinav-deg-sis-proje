namespace Sds.Core.Enums;

public static class AuditActions
{
    public const string Create = "Create";
    public const string Update = "Update";
    public const string Delete = "Delete";
    public const string HardDelete = "HardDelete";
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Export = "Export";
    public const string Lock = "Lock";
    public const string Unlock = "Unlock";
    public const string Archive = "Archive";

    /// <summary>Beklenmeyen uygulama hatası (Dekanlık izler).</summary>
    public const string Error = "Error";
}
