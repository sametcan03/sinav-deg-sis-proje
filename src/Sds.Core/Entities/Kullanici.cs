using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class Kullanici : TemelVarlik
{
    public string Eposta { get; set; } = string.Empty;
    public string SifreKarmasi { get; set; } = string.Empty;
    public string TamAd { get; set; } = string.Empty;
    public string KadroNumarasi { get; set; } = string.Empty;
    public KullaniciRolleri Roller { get; set; } = KullaniciRolleri.OgretimElemani;
    public bool AktifMi { get; set; } = true;
    public bool SifreDegistirmesiGerekir { get; set; } = true;

    /// <summary>Her kullanıcı bir bölüme bağlıdır; fakültesi bölümünden gelir (Dekanlık kapsamı da buradan).</summary>
    public Guid? BolumId { get; set; }
    public Bolum? Bolum { get; set; }

    public DateTime? SonGirisZamani { get; set; }
    public int BasarisizGirisSayisi { get; set; }
    public DateTime? KilitliKadar { get; set; }

    public ICollection<DersOgretimElemani> DersAtamalari { get; set; } = new List<DersOgretimElemani>();
}
