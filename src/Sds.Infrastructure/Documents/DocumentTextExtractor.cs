using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Sds.Application.Abstractions;
using UglyToad.PdfPig;

namespace Sds.Infrastructure.Documents;

internal sealed class DocumentTextExtractor : IDocumentTextExtractor
{
    public const string PdfMediaType = "application/pdf";
    public const string DocxMediaType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    static DocumentTextExtractor() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public ExtractedDocument Extract(string fileName, byte[] data) =>
        Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => new ExtractedDocument(FromPdf(data), PdfMediaType),
            ".docx" => new ExtractedDocument(FromDocx(data), DocxMediaType),
            ".txt" or ".text" or "" => new ExtractedDocument(FromText(data), "text/plain"),
            var ext => throw new NotSupportedException($"'{ext}' dosyaları desteklenmiyor (PDF, DOCX ya da TXT yükleyin).")
        };

    private static string FromPdf(byte[] data)
    {
        using var document = PdfDocument.Open(data);
        var text = new StringBuilder();
        foreach (var page in document.GetPages())
        {
            // Satır yapısını korumak için kelimeleri satır satır birleştir.
            foreach (var line in page.GetWords()
                         .GroupBy(w => Math.Round(w.BoundingBox.Bottom, 0))
                         .OrderByDescending(g => g.Key))
                text.AppendLine(string.Join(' ', line.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text)));
            text.AppendLine();
        }
        return text.ToString();
    }

    private static string FromDocx(byte[] data)
    {
        using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
        var entry = zip.GetEntry("word/document.xml")
            ?? throw new NotSupportedException("Geçerli bir Word (.docx) dosyası değil.");
        using var stream = entry.Open();
        var body = XDocument.Load(stream).Root?.Element(W + "body");
        if (body is null)
            return string.Empty;

        var text = new StringBuilder();
        foreach (var paragraph in body.Descendants(W + "p"))
        {
            foreach (var node in paragraph.Descendants())
            {
                if (node.Name == W + "t") text.Append(node.Value);
                else if (node.Name == W + "tab") text.Append('\t');
                else if (node.Name == W + "br") text.AppendLine();
            }
            text.AppendLine();
        }
        return text.ToString();
    }

    /// <summary>UTF-8 (BOM'lu/BOM'suz); geçerli UTF-8 değilse Türkçe Windows kodlaması (1254) varsayılır.</summary>
    private static string FromText(byte[] data)
    {
        try
        {
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            return utf8.GetString(data).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.GetEncoding(1254).GetString(data);
        }
    }
}
