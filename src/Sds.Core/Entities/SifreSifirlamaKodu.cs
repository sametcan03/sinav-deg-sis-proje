using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>E-postaya gönderilen tek kullanımlık şifre sıfırlama kodu (yalnızca özeti saklanır).</summary>
public class SifreSifirlamaKodu : TemelVarlik
{
    public Guid KullaniciId { get; set; }
    public Kullanici Kullanici { get; set; } = null!;

    public string KodKarmasi { get; set; } = string.Empty;
    public DateTime BitisZamani { get; set; }
    public int DenemeSayisi { get; set; }
    public DateTime? KullanimZamani { get; set; }
}
