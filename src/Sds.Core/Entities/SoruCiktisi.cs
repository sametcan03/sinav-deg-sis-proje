using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class SoruCiktisi
{
    public Guid SinavSoruId { get; set; }
    public SinavSorusu SinavSorusu { get; set; } = null!;

    public Guid OgrenmeCiktiId { get; set; }
    public OgrenmeCiktisi OgrenmeCiktisi { get; set; } = null!;

    public BaglantiDurumu Durum { get; set; } = BaglantiDurumu.Onayli;
    public BaglantiKaynagi Kaynak { get; set; } = BaglantiKaynagi.Elle;

    /// <summary>Birincil ilişki: sorunun asıl ölçtüğü çıktı (soru başına en fazla bir).</summary>
    public bool BirincilMi { get; set; }

    /// <summary>Sorunun puanından bu çıktıya düşen pay (%). Boşsa sorunun çıktıları arasında eşit bölünür; doluysa toplam 100.</summary>
    public decimal? Agirlik { get; set; }

    public decimal? Guven { get; set; }
    public string? Dayanak { get; set; }
    public string? AiModeli { get; set; }

    public Guid? InceleyenKullaniciId { get; set; }
    public DateTime? IncelenmeZamani { get; set; }
}
