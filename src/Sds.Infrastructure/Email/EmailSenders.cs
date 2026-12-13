using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Logging;
using Sds.Application.Abstractions;

namespace Sds.Infrastructure.Email;

/// <summary>Email bölümü: Smtp:Host doluysa SMTP ile gönderilir; değilse ileti PickupDirectory klasörüne/günlüğe yazılır.</summary>
public class EpostaSecenekleri
{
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
            await File.WriteAllTextAsync(yol, $"To: {kime}\nFrom: {secenekler.Kimden}\nSubject: {konu}\n\n{govde}", Encoding.UTF8, ct);
            gunlukcu.LogWarning("SMTP yapılandırılmamış; {To} adresine e-posta {Path} dosyasına yazıldı.", kime, yol);
        }
        else
            gunlukcu.LogWarning("SMTP yapılandırılmamış; {To} adresine \"{Subject}\" e-postası gönderilemedi (Email:Smtp:Host ya da Email:PickupDirectory ayarlayın).", kime, konu);
    }
}
