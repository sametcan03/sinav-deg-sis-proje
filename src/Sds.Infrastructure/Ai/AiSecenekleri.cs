using Microsoft.Extensions.Configuration;

namespace Sds.Infrastructure.Ai;

/// <summary>
/// "Ai" ayar bölümü. Provider: "Claude", "Gemini" ya da "None" (kapalı). API anahtarı appsettings'e yazılmaz;
/// user-secrets ya da ortam değişkeni (Ai__Claude__ApiKey, Ai__Gemini__ApiKey) ile verilir.
/// </summary>
public class AiSecenekleri
{
    [ConfigurationKeyName("Provider")]
    public string Saglayici { get; set; } = "None";
    public ClaudeSecenekleri Claude { get; set; } = new();
    public GeminiSecenekleri Gemini { get; set; } = new();
}

public class ClaudeSecenekleri
{
    [ConfigurationKeyName("ApiKey")]
    public string? ApiAnahtari { get; set; }
    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>low, medium, high, xhigh, max. Eşleştirme ve analiz için high önerilir.</summary>
    [ConfigurationKeyName("Effort")]
    public string Caba { get; set; } = "high";

    /// <summary>Boşsa Anthropic'in varsayılan adresi kullanılır.</summary>
    [ConfigurationKeyName("BaseUrl")]
    public string? TemelUrl { get; set; }

    [ConfigurationKeyName("TimeoutSeconds")]

    public int ZamanAsimiSaniyesi { get; set; } = 300;
}

public class GeminiSecenekleri
{
    /// <summary>Google AI Studio anahtarı (aistudio.google.com › Get API key).</summary>
    [ConfigurationKeyName("ApiKey")]
    public string? ApiAnahtari { get; set; }

    /// <summary>"gemini-flash-latest" Google'ın güncel Flash modelini izleyen takma addır; belirli bir sürüm de yazılabilir.</summary>
    public string Model { get; set; } = "gemini-flash-latest";

    /// <summary>Boşsa Google'ın varsayılan adresi kullanılır (testte sahte sunucu verilir).</summary>
    [ConfigurationKeyName("BaseUrl")]
    public string? TemelUrl { get; set; }

    [ConfigurationKeyName("TimeoutSeconds")]

    public int ZamanAsimiSaniyesi { get; set; } = 300;
}
