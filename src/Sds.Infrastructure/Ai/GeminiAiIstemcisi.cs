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
internal sealed class GeminiAiIstemcisi(IOptions<AiSecenekleri> secenekler, ILogger<GeminiAiIstemcisi> gunlukcu) : IAiIstemcisi
{
    // Tek, uzun ömürlü istemci (soket tükenmesin); zaman aşımı istek başına uygulanır.
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private const string VarsayilanTemelUrl = "https://generativelanguage.googleapis.com";
    private readonly GeminiSecenekleri ayarlar = secenekler.Value.Gemini;

    public bool YapilandirildiMi => !string.IsNullOrWhiteSpace(ayarlar.ApiAnahtari);
    public string SaglayiciAdi => "Gemini";
    public bool DesteklermePdf => true;

    public async Task<AiYaniti> TamamlaAsync(AiIstegi istek, CancellationToken ct)
    {
        if (!YapilandirildiMi)
            throw new AiUlasilamazHatasi("Yapay zeka yapılandırılmamış (Ai:Gemini:ApiKey).");

        try
        {
            return await GonderAsync(istek, semayla: istek.JsonSemasi is not null, ct);
        }
        catch (GeminiSemaReddiHatasi ex)
        {
            gunlukcu.LogWarning("Gemini JSON şemasını kabul etmedi, şemasız JSON kipiyle yineleniyor: {Message}", ex.Message);
            return await GonderAsync(istek, semayla: false, ct);
        }
    }

    private async Task<AiYaniti> GonderAsync(AiIstegi istek, bool semayla, CancellationToken ct)
    {
        var parcalar = new JsonArray();
        foreach (var belge in istek.Belgeler)
            parcalar.Add(new JsonObject
            {
                ["inline_data"] = new JsonObject { ["mime_type"] = belge.MedyaTuru, ["data"] = Convert.ToBase64String(belge.Veri) },
            });
        var istem = istek.KullaniciIstemi;
        if (istek.JsonSemasi is not null && !semayla)
            istem += "\n\nYanıtı yalnızca şu JSON şemasına uyan tek bir JSON nesnesi olarak ver (açıklama ya da kod bloğu ekleme):\n" + istek.JsonSemasi;
        parcalar.Add(new JsonObject { ["text"] = istem });

        var uretim = new JsonObject { ["maxOutputTokens"] = istek.EnFazlaCiktiBelirtecleri };
        if (istek.JsonSemasi is not null)
        {
            uretim["responseMimeType"] = "application/json";
            if (semayla)
                uretim["responseJsonSchema"] = JsonNode.Parse(istek.JsonSemasi);
        }

        var govde = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = istek.SistemIstemi }) },
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = parcalar }),
            ["generationConfig"] = uretim,
        };

        var temelUrl = string.IsNullOrWhiteSpace(ayarlar.TemelUrl) ? VarsayilanTemelUrl : ayarlar.TemelUrl.TrimEnd('/');
        using var mesaj = new HttpRequestMessage(HttpMethod.Post,
            $"{temelUrl}/v1beta/models/{Uri.EscapeDataString(ayarlar.Model)}:generateContent")
        {
            Content = new StringContent(govde.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
        };
        // Anahtar adreste değil başlıkta gider (günlüklere düşmesin).
        mesaj.Headers.Add("x-goog-api-key", ayarlar.ApiAnahtari);

        using var zamanAsimi = CancellationTokenSource.CreateLinkedTokenSource(ct);
        zamanAsimi.CancelAfter(TimeSpan.FromSeconds(ayarlar.ZamanAsimiSaniyesi));
        HttpResponseMessage yanit;
        string metin;
        try
        {
            yanit = await Http.SendAsync(mesaj, zamanAsimi.Token);
            metin = await yanit.Content.ReadAsStringAsync(zamanAsimi.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            gunlukcu.LogError(ex, "Gemini API'ye ulaşılamadı");
            throw new AiUlasilamazHatasi("Yapay zeka servisine ulaşılamadı.", ex);
        }

        using var json = DeneAyristir(metin);
        if (!yanit.IsSuccessStatusCode)
        {
            var hata = json?.RootElement.TryGetProperty("error", out var e) == true && e.TryGetProperty("message", out var m)
                ? m.GetString() ?? metin
                : metin;
            if (semayla && yanit.StatusCode == System.Net.HttpStatusCode.BadRequest
                && hata.Contains("schema", StringComparison.OrdinalIgnoreCase))
                throw new GeminiSemaReddiHatasi(hata);
            gunlukcu.LogError("Gemini API hatası {Status}: {Error}", (int)yanit.StatusCode, hata);
            throw new AiUlasilamazHatasi($"Yapay zeka servisi hata verdi ({(int)yanit.StatusCode}): {hata}");
        }

        if (json is null || !json.RootElement.TryGetProperty("candidates", out var adaylar) || adaylar.GetArrayLength() == 0)
        {
            var gerekce = json?.RootElement.TryGetProperty("promptFeedback", out var f) == true && f.TryGetProperty("blockReason", out var b)
                ? b.GetString() : null;
            throw new AiUlasilamazHatasi(gerekce is null
                ? "Yapay zeka boş yanıt döndü."
                : $"Yapay zeka bu isteği yanıtlamayı reddetti ({gerekce}).");
        }

        var aday = adaylar[0];
        var bitirme = aday.TryGetProperty("finishReason", out var fr) ? fr.GetString() : null;
        if (bitirme == "MAX_TOKENS")
            throw new AiUlasilamazHatasi("Yapay zeka yanıtı uzunluk sınırında kesildi.");
        if (bitirme is "SAFETY" or "PROHIBITED_CONTENT" or "BLOCKLIST" or "RECITATION")
            throw new AiUlasilamazHatasi($"Yapay zeka bu isteği yanıtlamayı reddetti ({bitirme}).");

        var cikti = aday.TryGetProperty("content", out var icerik) && icerik.TryGetProperty("parts", out var disParcalar)
            ? string.Concat(disParcalar.EnumerateArray()
                .Where(p => !(p.TryGetProperty("thought", out var th) && th.ValueKind == JsonValueKind.True))
                .Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : null))
            : string.Empty;
        var model = json.RootElement.TryGetProperty("modelVersion", out var mv) ? mv.GetString() ?? ayarlar.Model : ayarlar.Model;
        return new AiYaniti(KodCitiAyikla(cikti), model);
    }

    private static JsonDocument? DeneAyristir(string metin)
    {
        try { return JsonDocument.Parse(metin); }
        catch (JsonException) { return null; }
    }

    /// <summary>Şemasız kipte model JSON'u ```json ... ``` içinde döndürebilir.</summary>
    private static string KodCitiAyikla(string metin)
    {
        var t = metin.Trim();
        if (!t.StartsWith("```"))
            return t;
        var baslangic = t.IndexOf('\n');
        var bitis = t.LastIndexOf("```", StringComparison.Ordinal);
        return baslangic >= 0 && bitis > baslangic ? t[(baslangic + 1)..bitis].Trim() : t;
    }

    private sealed class GeminiSemaReddiHatasi(string mesaj) : Exception(mesaj);
}
