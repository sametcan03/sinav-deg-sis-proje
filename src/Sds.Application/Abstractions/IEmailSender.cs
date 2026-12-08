namespace Sds.Application.Abstractions;

/// <summary>E-posta gönderimi (SMTP). Yapılandırma yoksa ileti günlüğe/klasöre yazılır.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}
