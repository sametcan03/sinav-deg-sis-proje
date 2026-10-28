namespace Sds.Application.Abstractions;

/// <summary>Modele gönderilen belge (ör. PDF sınav kağıdı). Desteklemeyen sağlayıcı metin sürümünü kullanır.</summary>
public record AiDocument(string MediaType, byte[] Data, string Title);

/// <param name="JsonSchema">Doluysa model yanıtı bu JSON şemasına uygun döner (yapılandırılmış çıktı).</param>
public record AiRequest(
    string SystemPrompt,
    string UserPrompt,
    IReadOnlyList<AiDocument> Documents,
    string? JsonSchema,
    int MaxOutputTokens = 16000);

public record AiResponse(string Text, string Model);

/// <summary>
/// Yapay zeka sağlayıcısı. Uygulama bu arayüzü kullanır; sağlayıcı (Claude, ileride başka) yapılandırmadan seçilir.
/// Hatalar <see cref="AiUnavailableException"/> olarak fırlatılır.
/// </summary>
public interface IAiClient
{
    bool IsConfigured { get; }
    string ProviderName { get; }
    bool SupportsPdf { get; }
    Task<AiResponse> CompleteAsync(AiRequest request, CancellationToken ct);
}

public class AiUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
