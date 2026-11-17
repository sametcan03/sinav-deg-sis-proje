namespace Sds.Api.Security;

public static class Policies
{
    /// <summary>Giriş yapmış herkes (şifre değiştirme zorunluluğu olsa bile).</summary>
    public const string Authenticated = "Authenticated";
    public const string AdminOnly = "AdminOnly";
    public const string CanViewAuditLogs = "CanViewAuditLogs";
    /// <summary>Akademik dönemleri açma, kapatma, arşivleme: Dekanlık (Admin ve Dekan).</summary>
    public const string CanManageTerms = "CanManageTerms";
}
