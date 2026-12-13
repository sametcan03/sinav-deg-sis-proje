using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class OptikKayit : TemelVarlik
{
    public Guid SinavId { get; set; }

    /// <summary>Okunduğu optik dosya; optikte okunmayan öğrenci için ekrandan girilen kayıtta null.</summary>
    public Guid? SinavDosyaId { get; set; }
    public SinavDosyasi? SinavDosyasi { get; set; }

    public int SatirNumarasi { get; set; }
    public string HamOgrenciNo { get; set; } = string.Empty;
    public string HamTamAd { get; set; } = string.Empty;
    public string? Kitapcik { get; set; }
    public string HamCevaplar { get; set; } = string.Empty;

    public EslestirmeDurumu EslestirmeDurumu { get; set; } = EslestirmeDurumu.Eslesmeyen;
    public Guid? OnerilenOgrenciId { get; set; }
    public double? EslestirmePuani { get; set; }
    public string? Not { get; set; }
}
