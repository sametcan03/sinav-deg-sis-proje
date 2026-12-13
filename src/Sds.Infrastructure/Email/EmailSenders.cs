using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Sds.Application.Abstractions;

namespace Sds.Infrastructure.Email;

/// <summary>
/// Email bölümü. Gönderim yolu: Provider = "Brevo" (HTTP API, Brevo:ApiKey), "Smtp" (Smtp:Host; üniversite SMTP, Brevo SMTP,
/// Mailpit, SES, SendGrid...) ya da boş/"Folder" (iletiler PickupDirectory klasörüne/günlüğe yazılır, kimseye gitmez).
/// Provider boşsa Brevo:ApiKey ya da Smtp:Host doluluğuna göre seçilir.
/// </summary>
public class EpostaSecenekleri
{
    [ConfigurationKeyName("Provider")]
    public string? Saglayici { get; set; }
    public BrevoSecenekleri Brevo { get; set; } = new();

    [ConfigurationKeyName("From")]
    public string Kimden { get; set; } = "sds@localhost";
    [ConfigurationKeyName("FromName")]
    public string GonderenAdi { get; set; } = "Sınav Değerlendirme Sistemi";
    public SmtpSecenekleri Smtp { get; set; } = new();

    /// <summary>SMTP yokken iletilerin .eml olarak yazılacağı klasör (geliştirme/test).</summary>
    [ConfigurationKeyName("PickupDirectory")]
    public string? SecimKlasoru { get; set; }
}

public class SmtpSecenekleri
{
    [ConfigurationKeyName("Host")]
    public string? Sunucu { get; set; }
    public int Port { get; set; } = 587;
    [ConfigurationKeyName("EnableSsl")]
    public bool EtkinlestirmeSsl { get; set; } = true;
    [ConfigurationKeyName("UserName")]
    public string? KullaniciAdi { get; set; }
    [ConfigurationKeyName("Password")]
    public string? Sifre { get; set; }
}

public class BrevoSecenekleri
{
    [ConfigurationKeyName("ApiKey")]
    public string? ApiAnahtari { get; set; }
    [ConfigurationKeyName("BaseUrl")]
    public string Adres { get; set; } = "https://api.brevo.com";
}

/// <summary>Brevo işlem e-postası HTTP API'si (SMTP portları kapalı barındırmalarda, ör. Render ücretsiz planı, çalışır).</summary>
public class BrevoEpostaGonderici(EpostaSecenekleri secenekler, HttpClient http) : IEpostaGonderici
{
    public async Task GonderAsync(string kime, string konu, string govde, CancellationToken ct)
    {
        using var istek = new HttpRequestMessage(HttpMethod.Post, $"{secenekler.Brevo.Adres.TrimEnd('/')}/v3/smtp/email")
        {
            Content = JsonContent.Create(new
            {
                sender = new { name = secenekler.GonderenAdi, email = secenekler.Kimden },
                to = new[] { new { email = kime } },
                subject = konu,
                textContent = govde
            })
        };
        istek.Headers.Add("api-key", secenekler.Brevo.ApiAnahtari);
        using var yanit = await http.SendAsync(istek, ct);
        if (!yanit.IsSuccessStatusCode)
            throw new InvalidOperationException($"Brevo e-posta gönderimi başarısız: {(int)yanit.StatusCode} {await yanit.Content.ReadAsStringAsync(ct)}");
    }
}

public class SmtpEpostaGonderici(EpostaSecenekleri secenekler) : IEpostaGonderici
{
    public async Task GonderAsync(string kime, string konu, string govde, CancellationToken ct)
    {
        using var mesaj = new MailMessage(new MailAddress(secenekler.Kimden, secenekler.GonderenAdi), new MailAddress(kime))
        {
            Subject = konu, Body = govde, BodyEncoding = Encoding.UTF8, SubjectEncoding = Encoding.UTF8
        };
        using var istemci = new SmtpClient(secenekler.Smtp.Sunucu, secenekler.Smtp.Port) { EnableSsl = secenekler.Smtp.EtkinlestirmeSsl };
        if (!string.IsNullOrEmpty(secenekler.Smtp.KullaniciAdi))
            istemci.Credentials = new NetworkCredential(secenekler.Smtp.KullaniciAdi, secenekler.Smtp.Sifre);
        await istemci.SendMailAsync(mesaj, ct);
    }
}

/// <summary>SMTP yapılandırılmamışsa: ileti klasöre yazılır (varsa) ve gönderilmediği günlüğe uyarı olarak düşer.</summary>
public class KlasorEpostaGonderici(EpostaSecenekleri secenekler, ILogger<KlasorEpostaGonderici> gunlukcu) : IEpostaGonderici
{
    public async Task GonderAsync(string kime, string konu, string govde, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(secenekler.SecimKlasoru))
        {
            Directory.CreateDirectory(secenekler.SecimKlasoru);
            var yol = Path.Combine(secenekler.SecimKlasoru, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.eml");
            await File.WriteAllTextAsync(yol, $"To: {kime}\nFrom: {secenekler.Kimden}\nSubject: {konu}\n\n{govde}", new UTF8Encoding(false), ct);
            gunlukcu.LogWarning("SMTP yapılandırılmamış; {To} adresine e-posta {Path} dosyasına yazıldı.", kime, yol);
        }
        else
            gunlukcu.LogWarning("SMTP yapılandırılmamış; {To} adresine \"{Subject}\" e-postası gönderilemedi (Email:Smtp:Host ya da Email:PickupDirectory ayarlayın).", kime, konu);
    }
}

/// <summary>
/// E-postalar kuyruğa alınır, arka planda gönderilir: istek gönderimi beklemez (yanıt süresi adresin kayıtlı olup
/// olmadığını belli etmez) ve geçici hatada üç kez yeniden denenir.
/// </summary>
public class EpostaKuyrugu : IEpostaGonderici
{
    public record Ileti(string Kime, string Konu, string Govde);

    private readonly Channel<Ileti> _kanal = Channel.CreateBounded<Ileti>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest });

    public ChannelReader<Ileti> Okuyucu => _kanal.Reader;

    public Task GonderAsync(string kime, string konu, string govde, CancellationToken ct) =>
        _kanal.Writer.WriteAsync(new Ileti(kime, konu, govde), ct).AsTask();
}

public class EpostaGondermeHizmeti(EpostaKuyrugu kuyruk, [Microsoft.Extensions.DependencyInjection.FromKeyedServices("gercek")] IEpostaGonderici gonderici,
    ILogger<EpostaGondermeHizmeti> gunlukcu) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var ileti in kuyruk.Okuyucu.ReadAllAsync(ct))
        {
            for (var deneme = 1; ; deneme++)
            {
                try
                {
                    await gonderici.GonderAsync(ileti.Kime, ileti.Konu, ileti.Govde, ct);
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    if (deneme >= 3)
                    {
                        // Kod içeren konu ve gövde günlüğe yazılmaz.
                        gunlukcu.LogError(ex, "E-posta {To} adresine gönderilemedi (3 deneme).", ileti.Kime);
                        break;
                    }
                    gunlukcu.LogWarning(ex, "E-posta gönderimi başarısız ({Attempt}/3), yeniden denenecek.", deneme);
                    await Task.Delay(TimeSpan.FromSeconds(5 * deneme), ct);
                }
            }
        }
    }
}
