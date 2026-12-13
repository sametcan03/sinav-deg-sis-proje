using System.Text.RegularExpressions;

namespace Sds.Application.Mapping;

/// <summary>
/// Sınav kağıdının metninden soruları ayırır: "1.", "1)", "Soru 1:" gibi sırayla artan numaralarla başlayan
/// satırlar yeni bir soru başlatır; şıklar ve devam satırları o soruya eklenir.
/// </summary>
public static partial class SoruMetinAyristiricisi
{
    private const int EnFazlaUzunluk = 4000;

    public static Dictionary<int, string> Ayristir(string metin)
    {
        var sonuc = new Dictionary<int, List<string>>();
        var guncel = 0;
        foreach (var ham in metin.Replace("\r", "").Split('\n'))
        {
            var dize = ham.Trim();
            if (dize.Length == 0)
                continue;
            var m = DesenBaslat().Match(dize);
            // Yalnızca beklenen sıradaki numara yeni soru sayılır (metin içindeki "2." gibi sayılar karışmasın).
            if (m.Success && int.Parse(m.Groups[1].Value) == guncel + 1)
            {
                guncel++;
                sonuc[guncel] = [m.Groups[2].Value.Trim()];
            }
            else if (guncel > 0)
                sonuc[guncel].Add(dize);
        }
        return sonuc.ToDictionary(r => r.Key, r =>
        {
            var birlesik = string.Join("\n", r.Value.Where(l => l.Length > 0));
            return birlesik.Length > EnFazlaUzunluk ? birlesik[..EnFazlaUzunluk] : birlesik;
        });
    }

    [GeneratedRegex(@"^(?:soru\s*)?(\d{1,3})\s*[.)\-:]\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex DesenBaslat();
}
