namespace Sds.Application.Abstractions;

public record CikarilanBelge(string Metin, string MedyaTuru);

/// <summary>Yüklenen belgeden düz metin çıkarır (PDF, DOCX, TXT).</summary>
public interface IBelgeMetinCikaricisi
{
    /// <summary>Desteklenen uzantılar: .pdf, .docx, .txt. Desteklenmeyen biçimde <see cref="NotSupportedException"/> fırlatır.</summary>
    CikarilanBelge Cikar(string dosyaAdi, byte[] veri);
}
