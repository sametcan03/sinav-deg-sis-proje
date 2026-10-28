namespace Sds.Application.Abstractions;

public record ExtractedDocument(string Text, string MediaType);

/// <summary>Yüklenen belgeden düz metin çıkarır (PDF, DOCX, TXT).</summary>
public interface IDocumentTextExtractor
{
    /// <summary>Desteklenen uzantılar: .pdf, .docx, .txt. Desteklenmeyen biçimde <see cref="NotSupportedException"/> fırlatır.</summary>
    ExtractedDocument Extract(string fileName, byte[] data);
}
