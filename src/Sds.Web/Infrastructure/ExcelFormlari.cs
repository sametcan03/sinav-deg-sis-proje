using Sds.Application.Abstractions;

namespace Sds.Web.Infrastructure;

/// <summary>Excel formlarının başlığı: kurum adı ve logosu ("Branding") ile doküman bilgileri ("Reports:Form").</summary>
public class ExcelFormlari(IConfiguration ayar, IWebHostEnvironment ortam)
{
    public const string IcerikTuru = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public ExcelFormUstBilgisi UstBilgi()
    {
        byte[]? logo = null;
        if (ayar["Branding:Logo"] is { Length: > 0 } yol)
        {
            var dosya = Path.Combine(ortam.WebRootPath, yol.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(dosya))
                logo = File.ReadAllBytes(dosya);
        }
        return new ExcelFormUstBilgisi(ayar["Branding:Organization"] ?? "Üniversite", logo,
            ayar["Reports:Form:DocumentNo"], ayar["Reports:Form:RevisionDate"], ayar["Reports:Form:RevisionNo"]);
    }

    public static string DosyaAdi(string ad) => string.Join("_", ad.Split(Path.GetInvalidFileNameChars()));
}
