using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class SinavDosyasi : TemelVarlik
{
    public Guid SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;

    public DosyaCesiti Cesit { get; set; }
    public string AsilDosyaAdi { get; set; } = string.Empty;
    public string IcerikTuru { get; set; } = string.Empty;
    public long BoyutBaytlari { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public string? Kodlama { get; set; }

    public Guid YukleyenKullaniciId { get; set; }

    public SinavDosyaIcerigi? Icerik { get; set; }
}
