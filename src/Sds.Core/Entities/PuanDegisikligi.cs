using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>
/// Girilmiş bir puanın değişikliği (açık uçlu soru puanı ya da toplam not). Tamamlanmış sınavda gerekçe zorunludur.
/// </summary>
public class PuanDegisikligi : TemelVarlik
{
    public Guid SinavId { get; set; }
    public Sinav Sinav { get; set; } = null!;

    public Guid OgrenciId { get; set; }
    public Ogrenci Ogrenci { get; set; } = null!;

    /// <summary>Soru numarası; null ise toplam not.</summary>
    public int? SoruNumarasi { get; set; }

    public decimal? EskiPuan { get; set; }
    public decimal? YeniPuan { get; set; }
    public string? Gerekce { get; set; }

    public Guid DegistirenKullaniciId { get; set; }
}
