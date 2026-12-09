using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Sds.Application.Abstractions;

namespace Sds.Infrastructure.Ai;

/// <summary>
/// Google Gemini (generateContent REST API). PDF belgeleri satır içi (inline_data) gönderilir; yapılandırılmış
/// çıktı için JSON şeması verilir. Şemayı kabul etmeyen model/sürümde istek şemasız JSON kipiyle yinelenir
/// (şema isteme eklenir, yanıtı uygulama yine doğrular).
/// </summary>
internal sealed class GeminiAiClient(IOptions<AiOptions> options, ILogger<GeminiAiClient> logger) : IAiClient
{
    // Tek, uzun ömürlü istemci (soket tükenmesin); zaman aşımı istek başına uygulanır.
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private const string DefaultBaseUrl = "https://generativelanguage.googleapis.com";
    private readonly GeminiOptions settings = options.Value.Gemini;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(settings.ApiKey);
    public string ProviderName => "Gemini";
    public bool SupportsPdf => true;

    public async Task<AiResponse> CompleteAsync(AiRequest request, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new AiUnavailableException("Yapay zeka yapılandırılmamış (Ai:Gemini:ApiKey).");

        try
        {
            return await SendAsync(request, withSchema: request.JsonSchema is not null, ct);
        }
        catch (GeminiSchemaRejectedException ex)
        {
            logger.LogWarning("Gemini JSON şemasını kabul etmedi, şemasız JSON kipiyle yineleniyor: {Message}", ex.Message);
            return await SendAsync(request, withSchema: false, ct);
        }
    }

    private async Task<AiResponse> SendAsync(AiRequest request, bool withSchema, CancellationToken ct)
    {
        var parts = new JsonArray();
        foreach (var doc in request.Documents)
            parts.Add(new JsonObject
            {
                ["inline_data"] = new JsonObject { ["mime_type"] = doc.MediaType, ["data"] = Convert.ToBase64String(doc.Data) },
            });
        var prompt = request.UserPrompt;
        if (request.JsonSchema is not null && !withSchema)
            prompt += "\n\nYanıtı yalnızca şu JSON şemasına uyan tek bir JSON nesnesi olarak ver (açıklama ya da kod bloğu ekleme):\n" + request.JsonSchema;
        parts.Add(new JsonObject { ["text"] = prompt });

        var generation = new JsonObject { ["maxOutputTokens"] = request.MaxOutputTokens };
        if (request.JsonSchema is not null)
        {
            generation["responseMimeType"] = "application/json";
            if (withSchema)
                generation["responseJsonSchema"] = JsonNode.Parse(request.JsonSchema);
        }

        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = request.SystemPrompt }) },
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = parts }),
            ["generationConfig"] = generation,
        };

        var baseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl) ? DefaultBaseUrl : settings.BaseUrl.TrimEnd('/');
        using var message = new HttpRequestMessage(HttpMethod.Post,
            $"{baseUrl}/v1beta/models/{Uri.EscapeDataString(settings.Model)}:generateContent")
        {
            Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
        };
        // Anahtar adreste değil başlıkta gider (günlüklere düşmesin).
        message.Headers.Add("x-goog-api-key", settings.ApiKey);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        HttpResponseMessage response;
        string text;
        try
        {
            response = await Http.SendAsync(message, timeout.Token);
            text = await response.Content.ReadAsStringAsync(timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Gemini API'ye ulaşılamadı");
            throw new AiUnavailableException("Yapay zeka servisine ulaşılamadı.", ex);
        }

        using var json = TryParse(text);
        if (!response.IsSuccessStatusCode)
        {
            var error = json?.RootElement.TryGetProperty("error", out var e) == true && e.TryGetProperty("message", out var m)
                ? m.GetString() ?? text
                : text;
            if (withSchema && response.StatusCode == System.Net.HttpStatusCode.BadRequest
                && error.Contains("schema", StringComparison.OrdinalIgnoreCase))
                throw new GeminiSchemaRejectedException(error);
            logger.LogError("Gemini API hatası {Status}: {Error}", (int)response.StatusCode, error);
            throw new AiUnavailableException($"Yapay zeka servisi hata verdi ({(int)response.StatusCode}): {error}");
        }

        if (json is null || !json.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            var reason = json?.RootElement.TryGetProperty("promptFeedback", out var f) == true && f.TryGetProperty("blockReason", out var b)
                ? b.GetString() : null;
            throw new AiUnavailableException(reason is null
                ? "Yapay zeka boş yanıt döndü."
                : $"Yapay zeka bu isteği yanıtlamayı reddetti ({reason}).");
        }

        var candidate = candidates[0];
        var finish = candidate.TryGetProperty("finishReason", out var fr) ? fr.GetString() : null;
        if (finish == "MAX_TOKENS")
            throw new AiUnavailableException("Yapay zeka yanıtı uzunluk sınırında kesildi.");
        if (finish is "SAFETY" or "PROHIBITED_CONTENT" or "BLOCKLIST" or "RECITATION")
            throw new AiUnavailableException($"Yapay zeka bu isteği yanıtlamayı reddetti ({finish}).");

        var output = candidate.TryGetProperty("content", out var content) && content.TryGetProperty("parts", out var outParts)
            ? string.Concat(outParts.EnumerateArray()
                .Where(p => !(p.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True))
                .Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : null))
            : string.Empty;
        var model = json.RootElement.TryGetProperty("modelVersion", out var mv) ? mv.GetString() ?? settings.Model : settings.Model;
        return new AiResponse(StripCodeFence(output), model);
    }

    private static JsonDocument? TryParse(string text)
    {
        try { return JsonDocument.Parse(text); }
        catch (JsonException) { return null; }
    }

    /// <summary>Şemasız kipte model JSON'u ```json ... ``` içinde döndürebilir.</summary>
    private static string StripCodeFence(string text)
    {
        var t = text.Trim();
        if (!t.StartsWith("```"))
            return t;
        var start = t.IndexOf('\n');
        var end = t.LastIndexOf("```", StringComparison.Ordinal);
        return start >= 0 && end > start ? t[(start + 1)..end].Trim() : t;
    }

    private sealed class GeminiSchemaRejectedException(string message) : Exception(message);
}
