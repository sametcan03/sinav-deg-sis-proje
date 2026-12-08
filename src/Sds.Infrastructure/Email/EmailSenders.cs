using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Logging;
using Sds.Application.Abstractions;

namespace Sds.Infrastructure.Email;

/// <summary>Email bölümü: Smtp:Host doluysa SMTP ile gönderilir; değilse ileti PickupDirectory klasörüne/günlüğe yazılır.</summary>
public class EmailOptions
{
    public string From { get; set; } = "sds@localhost";
    public string FromName { get; set; } = "Sınav Değerlendirme Sistemi";
    public SmtpOptions Smtp { get; set; } = new();

    /// <summary>SMTP yokken iletilerin .eml olarak yazılacağı klasör (geliştirme/test).</summary>
    public string? PickupDirectory { get; set; }
}

public class SmtpOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? UserName { get; set; }
    public string? Password { get; set; }
}

public class SmtpEmailSender(EmailOptions options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        using var message = new MailMessage(new MailAddress(options.From, options.FromName), new MailAddress(to))
        {
            Subject = subject, Body = body, BodyEncoding = Encoding.UTF8, SubjectEncoding = Encoding.UTF8
        };
        using var client = new SmtpClient(options.Smtp.Host, options.Smtp.Port) { EnableSsl = options.Smtp.EnableSsl };
        if (!string.IsNullOrEmpty(options.Smtp.UserName))
            client.Credentials = new NetworkCredential(options.Smtp.UserName, options.Smtp.Password);
        await client.SendMailAsync(message, ct);
    }
}

/// <summary>SMTP yapılandırılmamışsa: ileti klasöre yazılır (varsa) ve gönderilmediği günlüğe uyarı olarak düşer.</summary>
public class PickupEmailSender(EmailOptions options, ILogger<PickupEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(options.PickupDirectory))
        {
            Directory.CreateDirectory(options.PickupDirectory);
            var path = Path.Combine(options.PickupDirectory, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.eml");
            await File.WriteAllTextAsync(path, $"To: {to}\nFrom: {options.From}\nSubject: {subject}\n\n{body}", Encoding.UTF8, ct);
            logger.LogWarning("SMTP yapılandırılmamış; {To} adresine e-posta {Path} dosyasına yazıldı.", to, path);
        }
        else
            logger.LogWarning("SMTP yapılandırılmamış; {To} adresine \"{Subject}\" e-postası gönderilemedi (Email:Smtp:Host ya da Email:PickupDirectory ayarlayın).", to, subject);
    }
}
