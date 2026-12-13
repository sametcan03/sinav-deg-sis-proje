namespace Sds.Core.Entities;

public class SinavDosyaIcerigi
{
    public Guid SinavDosyaId { get; set; }
    public SinavDosyasi SinavDosyasi { get; set; } = null!;

    public byte[] Veri { get; set; } = [];
}
