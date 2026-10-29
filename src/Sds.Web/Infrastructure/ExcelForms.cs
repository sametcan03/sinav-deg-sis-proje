using Sds.Application.Abstractions;

namespace Sds.Web.Infrastructure;

/// <summary>Excel formlarının başlığı: kurum adı ve logosu ("Branding") ile doküman bilgileri ("Reports:Form").</summary>
public class ExcelForms(IConfiguration config, IWebHostEnvironment env)
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public ExcelFormHeader Header()
    {
        byte[]? logo = null;
        if (config["Branding:Logo"] is { Length: > 0 } path)
        {
            var file = Path.Combine(env.WebRootPath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(file))
                logo = File.ReadAllBytes(file);
        }
        return new ExcelFormHeader(config["Branding:Organization"] ?? "Üniversite", logo,
            config["Reports:Form:DocumentNo"], config["Reports:Form:RevisionDate"], config["Reports:Form:RevisionNo"]);
    }

    public static string FileName(string name) => string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
}
