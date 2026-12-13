namespace Sds.Infrastructure.Auth;

public class JwtSecenekleri
{
    public string Yayinci { get; set; } = string.Empty;
    public string Hedef { get; set; } = string.Empty;
    public string ImzalamaAnahtari { get; set; } = string.Empty;
    public int BitisZamaniDakikasi { get; set; } = 60;
}
