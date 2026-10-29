using System.Globalization;
using System.Text;
using Sds.Application.Abstractions;
using Sds.Application.Common;

namespace Sds.Application.Grading;

/// <summary>
/// Excel'den okunan satırlarda başlık satırını bulur ve sütunlara adıyla erişir. Başlıklar büyük/küçük harf,
/// Türkçe karakter, boşluk ve noktalama farkı gözetmeden eşleşir (ör. "Öğrenci No" = "OGRENCINO").
/// </summary>
public class SheetTable
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    private const int MaxRows = 5000;
    private const int HeaderSearchRows = 20;

    private readonly IReadOnlyList<IReadOnlyList<string>> _rows;
    private readonly Dictionary<string, int> _columns;
    private readonly int _headerRow;

    private SheetTable(IReadOnlyList<IReadOnlyList<string>> rows, int headerRow)
    {
        _rows = rows;
        _headerRow = headerRow;
        _columns = new Dictionary<string, int>();
        for (var i = 0; i < rows[headerRow].Count; i++)
            _columns.TryAdd(Normalize(rows[headerRow][i]), i);
    }

    /// <summary>Başlık satırı: <paramref name="requiredAliases"/> gruplarının her birinden bir başlık içeren ilk satır.</summary>
    public static SheetTable Read(ISpreadsheetReader reader, string fileName, byte[] data, params string[][] requiredAliases)
    {
        if (data.Length == 0)
            throw new BadRequestException("Dosya boş.");
        if (data.Length > MaxFileBytes)
            throw new BadRequestException($"Dosya en fazla {MaxFileBytes / 1024 / 1024} MB olabilir.");

        IReadOnlyList<IReadOnlyList<string>> rows;
        try
        {
            rows = reader.ReadRows(fileName, data);
        }
        catch (InvalidDataException ex)
        {
            throw new BadRequestException(ex.Message);
        }
        if (rows.Count > MaxRows)
            throw new BadRequestException($"Dosya en fazla {MaxRows} satır içerebilir.");

        for (var r = 0; r < Math.Min(rows.Count, HeaderSearchRows); r++)
        {
            var headers = rows[r].Select(Normalize).ToHashSet();
            if (requiredAliases.All(group => group.Any(a => headers.Contains(Normalize(a)))))
                return new SheetTable(rows, r);
        }
        throw new BadRequestException(
            $"Başlık satırı bulunamadı. Dosyada şu sütunlar olmalı: {string.Join(", ", requiredAliases.Select(g => g[0]))}.");
    }

    /// <summary>Başlık satırından sonraki, tamamen boş olmayan satırlar (1'den başlayan Excel satır numarasıyla).</summary>
    public IEnumerable<(int RowNumber, IReadOnlyList<string> Cells)> DataRows() =>
        _rows.Skip(_headerRow + 1)
            .Select((cells, i) => (RowNumber: _headerRow + i + 2, Cells: cells))
            .Where(r => r.Cells.Any(c => !string.IsNullOrWhiteSpace(c)));

    /// <summary>Takma adlardan biriyle eşleşen ilk sütunun sırası; yoksa null.</summary>
    public int? Column(params string[] aliases) =>
        aliases.Select(a => _columns.TryGetValue(Normalize(a), out var i) ? i : (int?)null).FirstOrDefault(i => i is not null);

    public static string Cell(IReadOnlyList<string> cells, int? column) =>
        column is { } c && c < cells.Count ? cells[c].Trim() : string.Empty;

    /// <summary>"85", "85,5", "85.5" biçimlerini okur; boşsa null.</summary>
    public static bool TryParseScore(string text, out decimal? value)
    {
        value = null;
        text = text.Trim();
        if (text.Length == 0)
            return true;
        if (decimal.TryParse(text.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v))
        {
            value = v;
            return true;
        }
        return false;
    }

    /// <summary>Başlık karşılaştırması için: büyük harf, Türkçe karakterler sadeleşir, harf/rakam dışı atılır.</summary>
    public static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.Trim())
        {
            var c = ch switch
            {
                'ı' or 'I' or 'i' or 'İ' => 'I',
                'ğ' or 'Ğ' => 'G',
                'ü' or 'Ü' => 'U',
                'ş' or 'Ş' => 'S',
                'ö' or 'Ö' => 'O',
                'ç' or 'Ç' => 'C',
                _ => char.ToUpperInvariant(ch)
            };
            if (char.IsLetterOrDigit(c))
                sb.Append(c);
        }
        return sb.ToString();
    }
}
