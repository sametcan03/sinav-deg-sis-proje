namespace Sds.Core.Entities;

public class KitapcikSoruHaritasi
{
    public Guid SinavId { get; set; }
    public string Kitapcik { get; set; } = string.Empty;
    public int Konum { get; set; }
    public int SoruNumarasi { get; set; }
}
