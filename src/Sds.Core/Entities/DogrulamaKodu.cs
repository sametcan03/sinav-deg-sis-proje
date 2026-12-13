using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>
/// E-postaya gönderilen 6 haneli tek kullanımlık kod (ilk giriş ve şifre sıfırlama). Kodun ve kod doğrulanınca verilen
/// şifre belirleme belirtecinin yalnız özeti saklanır.
/// </summary>
public class DogrulamaKodu : TemelVarlik
{
    public Guid KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;

    public DogrulamaAmaci Amac { get; set; }
    public string KodKarmasi { get; set; } = string.Empty;
    public DateTime BitisZamani { get; set; }
    public int DenemeSayisi { get; set; }

    /// <summary>Kod doğru girildiğinde dolar; şifre belirleme belirteci bu andan itibaren kısa süre geçerlidir.</summary>
    public DateTime? DogrulamaZamani { get; set; }
    public string? BelirtecKarmasi { get; set; }

    /// <summary>Şifre belirlendiğinde, deneme hakkı bittiğinde ya da yeni kod istendiğinde dolar (kod artık geçersiz).</summary>
    public DateTime? KullanimZamani { get; set; }
    public string? IpAdresi { get; set; }
}
