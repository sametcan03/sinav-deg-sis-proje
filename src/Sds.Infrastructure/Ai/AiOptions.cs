namespace Sds.Infrastructure.Ai;

/// <summary>
/// "Ai" ayar bölümü. Provider: "Claude", "Gemini" ya da "None" (kapalı). API anahtarı appsettings'e yazılmaz;
/// user-secrets ya da ortam değişkeni (Ai__Claude__ApiKey, Ai__Gemini__ApiKey) ile verilir.
/// </summary>
public class AiOptions
{
    public string Provider { get; set; } = "None";
    public ClaudeOptions Claude { get; set; } = new();
    public GeminiOptions Gemini { get; set; } = new();
}

public class ClaudeOptions
{
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>low, medium, high, xhigh, max. Eşleştirme ve analiz için high önerilir.</summary>
    public string Effort { get; set; } = "high";

    /// <summary>Boşsa Anthropic'in varsayılan adresi kullanılır.</summary>
    public string? BaseUrl { get; set; }

    public int TimeoutSeconds { get; set; } = 300;
}

public class GeminiOptions
{
    /// <summary>Google AI Studio anahtarı (aistudio.google.com › Get API key).</summary>
    public string? ApiKey { get; set; }

    /// <summary>"gemini-flash-latest" Google'ın güncel Flash modelini izleyen takma addır; belirli bir sürüm de yazılabilir.</summary>
    public string Model { get; set; } = "gemini-flash-latest";

    /// <summary>Boşsa Google'ın varsayılan adresi kullanılır (testte sahte sunucu verilir).</summary>
    public string? BaseUrl { get; set; }

    public int TimeoutSeconds { get; set; } = 300;
}
