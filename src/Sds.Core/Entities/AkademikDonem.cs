using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>
/// Bir fakültenin akademik dönemi (örn. 2026-2027 Güz). Dersler bir döneme bağlıdır; her fakültenin Dekanlığı
/// kendi dönemlerini açar ve kapatır.
/// </summary>
public class AkademikDonem : TemelVarlik
{
    public Guid FakulteId { get; set; }
    public Fakulte Fakulte { get; set; } = null!;

    /// <summary>Örn. 2026-2027</summary>
    public string Yil { get; set; } = string.Empty;
    public Donem Sezon { get; set; }
    public DonemDurumu Durum { get; set; } = DonemDurumu.Acik;

    /// <summary>Dönemde geçerli not kuralları sürümü. Yalnızca açık dönemin sürümü değişebilir.</summary>
    public Guid NotlandirmaKuralSetId { get; set; }
    public NotlandirmaKuralSeti NotlandirmaKuralSeti { get; set; } = null!;

    public DateTime? KapanisZamani { get; set; }
    public DateTime? ArsivlenmeZamani { get; set; }

    public ICollection<Ders> Dersler { get; set; } = new List<Ders>();
}
