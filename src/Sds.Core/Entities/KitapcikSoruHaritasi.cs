namespace Sds.Core.Entities;

public class KitapcikSoruHaritasi
{
    public Guid SinavId { get; set; }
    public string Kitapcik { get; set; } = string.Empty;
    public int Konum { get; set; }
    public int SoruNumarasi { get; set; }

    /// <summary>
    /// §9 Şık sırası: bu kitapçıktaki A, B, C... şıklarının asıl (A kitapçığı) sorudaki karşılıkları; örn. "CABDE"
    /// = kitapçığın A şıkkı asıl sorunun C şıkkıdır. Null: şıklar aynı sırada.
    /// </summary>
    public string? SecenekSirasi { get; set; }
}
