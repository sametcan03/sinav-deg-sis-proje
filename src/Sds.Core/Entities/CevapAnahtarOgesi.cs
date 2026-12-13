namespace Sds.Core.Entities;

public class CevapAnahtarOgesi
{
    public Guid CevapAnahtarId { get; set; }
    public CevapAnahtari CevapAnahtari { get; set; } = null!;

    public int Konum { get; set; }
    public string DogruSecenekler { get; set; } = string.Empty;
}
