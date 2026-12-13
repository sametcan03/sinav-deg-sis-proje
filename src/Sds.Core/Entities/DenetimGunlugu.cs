namespace Sds.Core.Entities;

public class DenetimGunlugu
{
    public long Id { get; set; }
    public DateTime GerceklesmeZamani { get; set; } = DateTime.UtcNow;

    public Guid? KullaniciId { get; set; }
    public string KullaniciEpostasi { get; set; } = string.Empty;

    public string Islem { get; set; } = string.Empty;
    public string VarlikTuru { get; set; } = string.Empty;
    public string? VarlikId { get; set; }

    public string? EskiDegerler { get; set; }
    public string? YeniDegerler { get; set; }
    public string? Ozet { get; set; }
    public string? IpAdresi { get; set; }
}
