using Sds.Application.Abstractions;

namespace Sds.Api.Controllers;

internal static class FormHeader
{
    /// <summary>Excel formlarının başlığı: "Branding:Organization" ve "Reports:Form" ayarları.</summary>
    public static ExcelFormHeader From(IConfiguration config) => new(
        config["Branding:Organization"] ?? "Üniversite",
        null,
        config["Reports:Form:DocumentNo"],
        config["Reports:Form:RevisionDate"],
        config["Reports:Form:RevisionNo"]);

    public static string FileName(string name) => string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
}
