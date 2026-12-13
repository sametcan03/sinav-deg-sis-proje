namespace Sds.Web.Infrastructure;

public static class BaglantiDizeleri
{
    /// <summary>"postgres://kullanici:sifre@sunucu:port/veritabani" adresini Npgsql bağlantı metnine çevirir.</summary>
    public static string? VeritabaniUrldenOlustur(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        var uri = new Uri(url);
        var kullaniciBilgisi = uri.UserInfo.Split(':', 2);
        var port = uri.Port > 0 ? uri.Port : 5432;

        return $"Host={uri.Host};Port={port};Database={uri.AbsolutePath.TrimStart('/')};" +
               $"Username={Uri.UnescapeDataString(kullaniciBilgisi[0])};" +
               $"Password={Uri.UnescapeDataString(kullaniciBilgisi.ElementAtOrDefault(1) ?? "")};" +
               "SSL Mode=Prefer";
    }
}
