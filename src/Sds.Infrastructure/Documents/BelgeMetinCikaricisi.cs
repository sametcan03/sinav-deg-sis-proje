using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Sds.Application.Abstractions;
using UglyToad.PdfPig;

namespace Sds.Infrastructure.Documents;

internal sealed class BelgeMetinCikaricisi : IBelgeMetinCikaricisi
{
    public const string PdfMedyaTuru = "application/pdf";
    public const string DocxMedyaTuru = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    static BelgeMetinCikaricisi() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public CikarilanBelge Cikar(string dosyaAdi, byte[] veri) =>
        Path.GetExtension(dosyaAdi).ToLowerInvariant() switch
        {
            ".pdf" => new CikarilanBelge(PdftenOku(veri), PdfMedyaTuru),
            ".docx" => new CikarilanBelge(DocxtenOku(veri), DocxMedyaTuru),
            ".txt" or ".text" or "" => new CikarilanBelge(MetindenOku(veri), "text/plain"),
            var uzanti => throw new NotSupportedException($"'{uzanti}' dosyaları desteklenmiyor (PDF, DOCX ya da TXT yükleyin).")
        };

    private static string PdftenOku(byte[] veri)
    {
        using var belge = PdfDocument.Open(veri);
        var metin = new StringBuilder();
        foreach (var sayfa in belge.GetPages())
        {
            // Satır yapısını korumak için kelimeleri satır satır birleştir.
            foreach (var dize in sayfa.GetWords()
                         .GroupBy(w => Math.Round(w.BoundingBox.Bottom, 0))
                         .OrderByDescending(g => g.Key))
                metin.AppendLine(string.Join(' ', dize.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text)));
            metin.AppendLine();
        }
        return metin.ToString();
    }

    private static string DocxtenOku(byte[] veri)
    {
        using var zip = new ZipArchive(new MemoryStream(veri), ZipArchiveMode.Read);
        var girdi = zip.GetEntry("word/document.xml")
            ?? throw new NotSupportedException("Geçerli bir Word (.docx) dosyası değil.");
        using var akis = girdi.Open();
        var govde = XDocument.Load(akis).Root?.Element(W + "body");
        if (govde is null)
            return string.Empty;

        var metin = new StringBuilder();
        foreach (var paragraf in govde.Descendants(W + "p"))
        {
            foreach (var dugum in paragraf.Descendants())
            {
                if (dugum.Name == W + "t") metin.Append(dugum.Value);
                else if (dugum.Name == W + "tab") metin.Append('\t');
                else if (dugum.Name == W + "br") metin.AppendLine();
            }
            metin.AppendLine();
        }
        return metin.ToString();
    }

    /// <summary>UTF-8 (BOM'lu/BOM'suz); geçerli UTF-8 değilse Türkçe Windows kodlaması (1254) varsayılır.</summary>
    private static string MetindenOku(byte[] veri)
    {
        try
        {
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return utf8.GetString(veri).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(1254).GetString(veri);
        }
    }
}
