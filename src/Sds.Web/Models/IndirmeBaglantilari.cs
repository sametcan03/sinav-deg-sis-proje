namespace Sds.Web.Models;

/// <summary>6.2 Raporun PDF, Excel ve Word indirme bağlantıları (format sorgu değeriyle).</summary>
/// <param name="Id">Bağlantı grubunun kimliği (data-downloads); testler bununla bulur.</param>
/// <param name="Url">Biçim (pdf, excel, word) → indirme adresi.</param>
public record IndirmeBaglantilari(string Id, string Etiket, Func<string, string> Url);
