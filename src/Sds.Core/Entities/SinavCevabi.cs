namespace Sds.Core.Entities;

public class SinavCevabi
{
    public Guid SinavSonucId { get; set; }
    public SinavSonucu SinavSonucu { get; set; } = null!;

    public Guid SinavSoruId { get; set; }
    public SinavSorusu SinavSorusu { get; set; } = null!;

    public string? VerilenSecenek { get; set; }
    public decimal Puan { get; set; }
}
