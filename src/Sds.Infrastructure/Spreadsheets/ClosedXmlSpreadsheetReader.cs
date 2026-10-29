using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Sds.Application.Abstractions;

namespace Sds.Infrastructure.Spreadsheets;

/// <summary>.xlsx dosyalarını ClosedXML ile, .csv dosyalarını (; ya da , ayraçlı) doğrudan okur.</summary>
public sealed class ClosedXmlSpreadsheetReader : ISpreadsheetReader
{
    static ClosedXmlSpreadsheetReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public IReadOnlyList<IReadOnlyList<string>> ReadRows(string fileName, byte[] data)
    {
        if (Path.GetExtension(fileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return ReadCsv(data);

        try
        {
            using var workbook = new XLWorkbook(new MemoryStream(data));
            var sheet = workbook.Worksheets.First();
            var used = sheet.RangeUsed();
            if (used is null)
                return [];

            var lastColumn = used.LastColumn().ColumnNumber();
            var rows = new List<IReadOnlyList<string>>();
            for (var r = 1; r <= used.LastRow().RowNumber(); r++)
            {
                var row = sheet.Row(r);
                var cells = new string[lastColumn];
                for (var c = 1; c <= lastColumn; c++)
                    cells[c - 1] = CellText(row.Cell(c));
                rows.Add(cells);
            }
            return rows;
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("Excel dosyası okunamadı; dosyanın .xlsx biçiminde olduğundan emin olun.", ex);
        }
    }

    private static string CellText(IXLCell cell)
    {
        var value = cell.Value;
        // Sayılar kültürden bağımsız yazılır (85,5 değil 85.5); öğrenci numarası gibi tam sayılar ondalıksız.
        if (value.IsNumber)
            return value.GetNumber().ToString(CultureInfo.InvariantCulture);
        return cell.GetFormattedString().Trim();
    }

    private static List<IReadOnlyList<string>> ReadCsv(byte[] data)
    {
        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(data);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.GetEncoding(1254).GetString(data);
        }
        var lines = text.TrimStart('﻿').Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var separator = lines.FirstOrDefault(l => l.Length > 0)?.Count(c => c == ';') > 0 ? ';' : ',';
        return lines.Select(l => (IReadOnlyList<string>)l.Split(separator).Select(c => c.Trim().Trim('"')).ToList()).ToList();
    }
}
