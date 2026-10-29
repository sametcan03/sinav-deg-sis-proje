namespace Sds.Web.Infrastructure;

public static class ConnectionStrings
{
    /// <summary>"postgres://kullanici:sifre@sunucu:port/veritabani" adresini Npgsql bağlantı metnine çevirir.</summary>
    public static string? FromDatabaseUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        var uri = new Uri(url);
        var userInfo = uri.UserInfo.Split(':', 2);
        var port = uri.Port > 0 ? uri.Port : 5432;

        return $"Host={uri.Host};Port={port};Database={uri.AbsolutePath.TrimStart('/')};" +
               $"Username={Uri.UnescapeDataString(userInfo[0])};" +
               $"Password={Uri.UnescapeDataString(userInfo.ElementAtOrDefault(1) ?? "")};" +
               "SSL Mode=Prefer";
    }
}
