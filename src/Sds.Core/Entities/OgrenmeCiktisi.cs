using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class OgrenmeCiktisi : TemelVarlik
{
    public Guid DersId { get; set; }
    public Ders Ders { get; set; } = null!;

    public int Numara { get; set; }
    public string Aciklama { get; set; } = string.Empty;
    public CiktiKaynagi Kaynak { get; set; } = CiktiKaynagi.Elle;

    /// <summary>Aynı numaralı çıktının sürümü (1'den başlar). Soruya bağlı çıktının metni değişince yeni sürüm açılır.</summary>
    public int Surum { get; set; } = 1;

    /// <summary>
    /// Doluysa bu sürümün yerini alan yeni sürüm: eski sınavlar bu kayda bağlı kalır, ders sayfası ve yeni eşleştirmeler
    /// yalnızca güncel sürümü (bu alan boş olanı) kullanır.
    /// </summary>
    public Guid? DegistirenId { get; set; }
    public DateTime? DegistirilmeZamani { get; set; }

    public bool GuncelMi => DegistirenId is null;
}
