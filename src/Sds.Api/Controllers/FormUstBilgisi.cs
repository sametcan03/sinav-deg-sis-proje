using Sds.Application.Abstractions;

namespace Sds.Api.Controllers;

internal static class FormUstBilgisi
{
    /// <summary>Excel formlarının başlığı: "Branding:Organization" ve "Reports:Form" ayarları.</summary>
    public static ExcelFormUstBilgisi Kimden(IConfiguration ayar) => new(
        ayar["Branding:Organization"] ?? "Üniversite",
        null,
        ayar["Reports:Form:DocumentNo"],
        ayar["Reports:Form:RevisionDate"],
        ayar["Reports:Form:RevisionNo"]);

    public static string DosyaAdi(string ad) => string.Join("_", ad.Split(Path.GetInvalidFileNameChars()));
}
