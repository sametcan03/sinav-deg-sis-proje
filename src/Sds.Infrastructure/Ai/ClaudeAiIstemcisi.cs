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
internal sealed class ClaudeAiIstemcisi(IOptions<AiSecenekleri> secenekler, ILogger<ClaudeAiIstemcisi> gunlukcu) : IAiIstemcisi
{
    private readonly ClaudeSecenekleri ayarlar = secenekler.Value.Claude;
    private AnthropicClient? istemci;

    public bool YapilandirildiMi => !string.IsNullOrWhiteSpace(ayarlar.ApiAnahtari);
    public string SaglayiciAdi => "Claude";
    public bool DesteklermePdf => true;

    private AnthropicClient Istemci => istemci ??= IstemciOlustur();

    private AnthropicClient IstemciOlustur() => string.IsNullOrWhiteSpace(ayarlar.TemelUrl)
        ? new AnthropicClient
        {
            ApiKey = ayarlar.ApiAnahtari!,
            Timeout = TimeSpan.FromSeconds(ayarlar.ZamanAsimiSaniyesi),
        }
        : new AnthropicClient
        {
            ApiKey = ayarlar.ApiAnahtari!,
            Timeout = TimeSpan.FromSeconds(ayarlar.ZamanAsimiSaniyesi),
            BaseUrl = ayarlar.TemelUrl,
        };

    public async Task<AiYaniti> TamamlaAsync(AiIstegi istek, CancellationToken ct)
    {
        if (!YapilandirildiMi)
            throw new AiUlasilamazHatasi("Yapay zeka yapılandırılmamış (Ai:Claude:ApiKey).");

        List<BetaContentBlockParam> icerik = [];
        foreach (var belge in istek.Belgeler)
            icerik.Add(new BetaRequestDocumentBlock
            {
                Source = new BetaBase64PdfSource { Data = Convert.ToBase64String(belge.Veri) },
                Title = belge.Baslik,
            });
        icerik.Add(new BetaTextBlockParam { Text = istek.KullaniciIstemi });

        var parametreler = new MessageCreateParams
        {
            Model = ayarlar.Model,
            MaxTokens = istek.EnFazlaCiktiBelirtecleri,
            System = istek.SistemIstemi,
            Messages = [new BetaUserMessageParam { Content = icerik }],
            OutputConfig = new BetaOutputConfig
            {
                Effort = CabaAyristir(ayarlar.Caba),
                Format = istek.JsonSemasi is null
                    ? null
                    : new BetaJsonOutputFormat
                    {
                        Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(istek.JsonSemasi)!,
                    },
            },
            // Güvenlik sınıflandırıcısı reddederse istek aynı çağrı içinde yedek modelle yeniden yanıtlanır.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new BetaFallbacksParam(new Default()),
        };

        BetaMessage yanit;
        try
        {
            yanit = await Istemci.Beta.Messages.Create(parametreler, ct);
        }
        catch (AnthropicApiException ex)
        {
            gunlukcu.LogError(ex, "Claude API hatası");
            throw new AiUlasilamazHatasi($"Yapay zeka servisi hata verdi: {ex.Message}", ex);
        }
        catch (HttpRequestException ex)
        {
            gunlukcu.LogError(ex, "Claude API'ye ulaşılamadı");
            throw new AiUlasilamazHatasi("Yapay zeka servisine ulaşılamadı.", ex);
        }

        if (yanit.StopReason == "refusal")
            throw new AiUlasilamazHatasi("Yapay zeka bu isteği yanıtlamayı reddetti.");
        if (yanit.StopReason == "max_tokens")
            throw new AiUlasilamazHatasi("Yapay zeka yanıtı uzunluk sınırında kesildi.");

        var metin = string.Concat(yanit.Content
            .Select(b => b.TryPickText(out var t) ? t.Text : null)
            .Where(t => t is not null));
        return new AiYaniti(metin, yanit.Model);
    }

    private static Effort CabaAyristir(string value) => value.ToLowerInvariant() switch
    {
        "low" => Effort.Low,
        "medium" => Effort.Medium,
        "xhigh" => Effort.Xhigh,
        "max" => Effort.Max,
        _ => Effort.High,
    };
}

/// <summary>Yapay zeka kapalıyken kullanılır; çağrıldığında anlaşılır bir hata verir.</summary>
internal sealed class KapaliAiIstemcisi : IAiIstemcisi
{
    public bool YapilandirildiMi => false;
    public string SaglayiciAdi => "None";
    public bool DesteklermePdf => false;

    public Task<AiYaniti> TamamlaAsync(AiIstegi istek, CancellationToken ct) =>
        throw new AiUlasilamazHatasi("Yapay zeka kapalı. Ai:Provider (Claude ya da Gemini) ve sağlayıcının ApiKey ayarını yapın.");
}
