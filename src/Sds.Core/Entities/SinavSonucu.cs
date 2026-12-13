using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class SinavSonucu : TemelVarlik
{
    public Guid SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;

    public Guid OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;

    public KatilimDurumu Katilim { get; set; } = KatilimDurumu.Devamsiz;

    public Guid? OptikKayitId { get; set; }
    public OptikKayit? OptikKayit { get; set; }

    public string? Kitapcik { get; set; }
    public decimal? HamPuan { get; set; }
    public decimal? FinalPuani { get; set; }

    public ICollection<SinavCevabi> Cevaplar { get; set; } = new List<SinavCevabi>();
    public ICollection<PuanDuzeltmesi> Duzeltmeler { get; set; } = new List<PuanDuzeltmesi>();
}
