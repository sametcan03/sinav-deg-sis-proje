namespace Sds.Web.Models;

/// <summary>
/// Sayfa başlığı. İçerik yolu (breadcrumb) düzenin üstündeki şeritte gösterilir: kök "Sınav Değerlendirme
/// Sistemi", ardından <see cref="Breadcrumbs"/>, en sonda sayfanın başlığı (ya da <see cref="Crumb"/>).
/// </summary>
public record SayfaUstBilgisi(string Baslik, string? AltBaslik = null)
{
    public const string GezinmeYoluAnahtari = "sds-breadcrumbs";

    public List<(string Metin, string Url)> GezinmeYolu { get; init; } = [];

    /// <summary>İçerik yolundaki son öğe; boşsa başlık kullanılır.</summary>
    public string? YolParcasi { get; init; }

    /// <summary>Başlığın yanındaki küçük rozet (ör. akademik yıl).</summary>
    public string? Rozet { get; init; }
}
