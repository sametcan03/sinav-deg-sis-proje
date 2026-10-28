namespace Sds.Infrastructure.Ai;

/// <summary>
/// "Ai" ayar bölümü. Provider: "Claude" ya da "None" (kapalı). API anahtarı appsettings'e yazılmaz;
/// user-secrets ya da ortam değişkeni (Ai__Claude__ApiKey) ile verilir.
/// </summary>
public class AiOptions
{
    public string Provider { get; set; } = "None";
    public ClaudeOptions Claude { get; set; } = new();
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
