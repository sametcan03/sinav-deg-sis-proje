namespace Sds.Web.Models;

/// <summary>
/// Sayfa başlığı. İçerik yolu (breadcrumb) düzenin üstündeki şeritte gösterilir: kök "Sınav Değerlendirme
/// Sistemi", ardından <see cref="Breadcrumbs"/>, en sonda sayfanın başlığı (ya da <see cref="Crumb"/>).
/// </summary>
public record PageHeader(string Title, string? Subtitle = null)
{
    public const string BreadcrumbsKey = "sds-breadcrumbs";

    public List<(string Text, string Url)> Breadcrumbs { get; init; } = [];

    /// <summary>İçerik yolundaki son öğe; boşsa başlık kullanılır.</summary>
    public string? Crumb { get; init; }

    /// <summary>Başlığın yanındaki küçük rozet (ör. akademik yıl).</summary>
    public string? Badge { get; init; }
}
