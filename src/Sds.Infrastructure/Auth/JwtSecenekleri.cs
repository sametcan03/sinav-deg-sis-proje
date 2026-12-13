using Microsoft.Extensions.Configuration;

namespace Sds.Infrastructure.Auth;

public class JwtSecenekleri
{
    [ConfigurationKeyName("Issuer")]
    public string Yayinci { get; set; } = string.Empty;
    [ConfigurationKeyName("Audience")]
    public string Hedef { get; set; } = string.Empty;
    [ConfigurationKeyName("SigningKey")]
    public string ImzalamaAnahtari { get; set; } = string.Empty;
    [ConfigurationKeyName("ExpiresMinutes")]
    public int BitisZamaniDakikasi { get; set; } = 60;
}
