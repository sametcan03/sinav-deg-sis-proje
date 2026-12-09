using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Sds.Application.Abstractions;

namespace Sds.Infrastructure.Ai;

/// <summary>
/// Anthropic Claude (resmi C# SDK). PDF belgeleri doğrudan modele gönderilir; yapılandırılmış çıktı için
/// JSON şeması kullanılır. Güvenlik sınıflandırıcısı isteği reddederse sunucu tarafı yedek modele geçilir.
/// </summary>
internal sealed class ClaudeAiClient(IOptions<AiOptions> options, ILogger<ClaudeAiClient> logger) : IAiClient
{
    private readonly ClaudeOptions settings = options.Value.Claude;
    private AnthropicClient? client;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.ApiKey);
    public string ProviderName => "Claude";
    public bool SupportsPdf => true;

    private AnthropicClient Client => client ??= CreateClient();

    private AnthropicClient CreateClient() => string.IsNullOrWhiteSpace(settings.BaseUrl)
        ? new AnthropicClient
        {
            ApiKey = settings.ApiKey!,
            Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds),
        }
        : new AnthropicClient
        {
            ApiKey = settings.ApiKey!,
            Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds),
            BaseUrl = settings.BaseUrl,
        };

    public async Task<AiResponse> CompleteAsync(AiRequest request, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new AiUnavailableException("Yapay zeka yapılandırılmamış (Ai:Claude:ApiKey).");

        List<BetaContentBlockParam> content = [];
        foreach (var doc in request.Documents)
            content.Add(new BetaRequestDocumentBlock
            {
                Source = new BetaBase64PdfSource { Data = Convert.ToBase64String(doc.Data) },
                Title = doc.Title,
            });
        content.Add(new BetaTextBlockParam { Text = request.UserPrompt });

        var parameters = new MessageCreateParams
        {
            Model = settings.Model,
            MaxTokens = request.MaxOutputTokens,
            System = request.SystemPrompt,
            Messages = [new BetaUserMessageParam { Content = content }],
            OutputConfig = new BetaOutputConfig
            {
                Effort = ParseEffort(settings.Effort),
                Format = request.JsonSchema is null
                    ? null
                    : new BetaJsonOutputFormat
                    {
                        Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(request.JsonSchema)!,
                    },
            },
            // Güvenlik sınıflandırıcısı reddederse istek aynı çağrı içinde yedek modelle yeniden yanıtlanır.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new BetaFallbacksParam(new Default()),
        };

        BetaMessage response;
        try
        {
            response = await Client.Beta.Messages.Create(parameters, ct);
        }
        catch (AnthropicApiException ex)
        {
            logger.LogError(ex, "Claude API hatası");
            throw new AiUnavailableException($"Yapay zeka servisi hata verdi: {ex.Message}", ex);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Claude API'ye ulaşılamadı");
            throw new AiUnavailableException("Yapay zeka servisine ulaşılamadı.", ex);
        }

        if (response.StopReason == "refusal")
            throw new AiUnavailableException("Yapay zeka bu isteği yanıtlamayı reddetti.");
        if (response.StopReason == "max_tokens")
            throw new AiUnavailableException("Yapay zeka yanıtı uzunluk sınırında kesildi.");

        var text = string.Concat(response.Content
            .Select(b => b.TryPickText(out var t) ? t.Text : null)
            .Where(t => t is not null));
        return new AiResponse(text, response.Model);
    }

    private static Effort ParseEffort(string value) => value.ToLowerInvariant() switch
    {
        "low" => Effort.Low,
        "medium" => Effort.Medium,
        "xhigh" => Effort.Xhigh,
        "max" => Effort.Max,
        _ => Effort.High,
    };
}

/// <summary>Yapay zeka kapalıyken kullanılır; çağrıldığında anlaşılır bir hata verir.</summary>
internal sealed class DisabledAiClient : IAiClient
{
    public bool IsConfigured => false;
    public string ProviderName => "None";
    public bool SupportsPdf => false;

    public Task<AiResponse> CompleteAsync(AiRequest request, CancellationToken ct) =>
        throw new AiUnavailableException("Yapay zeka kapalı. Ai:Provider (Claude ya da Gemini) ve sağlayıcının ApiKey ayarını yapın.");
}
