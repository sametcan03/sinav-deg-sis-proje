using System.Text.RegularExpressions;

namespace Sds.Application.Mapping;

/// <summary>
/// Sınav kağıdının metninden soruları ayırır: "1.", "1)", "Soru 1:" gibi sırayla artan numaralarla başlayan
/// satırlar yeni bir soru başlatır; şıklar ve devam satırları o soruya eklenir.
/// </summary>
public static partial class QuestionTextParser
{
    private const int MaxLength = 4000;

    public static Dictionary<int, string> Parse(string text)
    {
        var result = new Dictionary<int, List<string>>();
        var current = 0;
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
                continue;
            var m = StartRegex().Match(line);
            // Yalnızca beklenen sıradaki numara yeni soru sayılır (metin içindeki "2." gibi sayılar karışmasın).
            if (m.Success && int.Parse(m.Groups[1].Value) == current + 1)
            {
                current++;
                result[current] = [m.Groups[2].Value.Trim()];
            }
            else if (current > 0)
                result[current].Add(line);
        }
        return result.ToDictionary(r => r.Key, r =>
        {
            var joined = string.Join("\n", r.Value.Where(l => l.Length > 0));
            return joined.Length > MaxLength ? joined[..MaxLength] : joined;
        });
    }

    [GeneratedRegex(@"^(?:soru\s*)?(\d{1,3})\s*[.)\-:]\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex StartRegex();
}
