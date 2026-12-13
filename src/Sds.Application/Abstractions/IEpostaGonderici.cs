namespace Sds.Application.Abstractions;

/// <summary>E-posta gönderimi (SMTP). Yapılandırma yoksa ileti günlüğe/klasöre yazılır.</summary>
public interface IEpostaGonderici
{
    Task GonderAsync(string kime, string konu, string govde, CancellationToken ct);
}
