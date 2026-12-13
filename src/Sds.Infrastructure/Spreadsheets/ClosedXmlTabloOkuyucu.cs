using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Sds.Application.Abstractions;

namespace Sds.Infrastructure.Spreadsheets;

/// <summary>.xlsx dosyalarını ClosedXML ile, .csv dosyalarını (; ya da , ayraçlı) doğrudan okur.</summary>
public sealed class ClosedXmlTabloOkuyucu : ITabloOkuyucusu
{
    static ClosedXmlTabloOkuyucu() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public IReadOnlyList<IReadOnlyList<string>> SatirlarOku(string dosyaAdi, byte[] veri)
    {
        if (Path.GetExtension(dosyaAdi).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return CsvOku(veri);

        try
        {
            using var calismaKitabi = new XLWorkbook(new MemoryStream(veri));
            var sayfa = calismaKitabi.Worksheets.First();
            var kullanilan = sayfa.RangeUsed();
            if (kullanilan is null)
                return [];

            var sonSutun = kullanilan.LastColumn().ColumnNumber();
            var satirlar = new List<IReadOnlyList<string>>();
            for (var r = 1; r <= kullanilan.LastRow().RowNumber(); r++)
            {
                var satir = sayfa.Row(r);
                var hucreler = new string[sonSutun];
                for (var c = 1; c <= sonSutun; c++)
                    hucreler[c - 1] = HucreMetni(satir.Cell(c));
                satirlar.Add(hucreler);
            }
            return satirlar;
        }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("Excel dosyası okunamadı; dosyanın .xlsx biçiminde olduğundan emin olun.", ex);
        }
    }

    private static string HucreMetni(IXLCell hucre)
    {
        var value = hucre.Value;
        // Sayılar kültürden bağımsız yazılır (85,5 değil 85.5); öğrenci numarası gibi tam sayılar ondalıksız.
        if (value.IsNumber)
            return value.GetNumber().ToString(CultureInfo.InvariantCulture);
        return hucre.GetFormattedString().Trim();
    }

    private static List<IReadOnlyList<string>> CsvOku(byte[] veri)
    {
        string metin;
        try
        {
            metin = new UTF8Encoding(false, true).GetString(veri);
        }
        catch (DecoderFallbackException)
        {
            metin = Encoding.GetEncoding(1254).GetString(veri);
        }
        var dizeler = metin.TrimStart('﻿').Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var ayirici = dizeler.FirstOrDefault(l => l.Length > 0)?.Count(c => c == ';') > 0 ? ';' : ',';
        return dizeler.Select(l => (IReadOnlyList<string>)l.Split(ayirici).Select(c => c.Trim().Trim('"')).ToList()).ToList();
    }
}
