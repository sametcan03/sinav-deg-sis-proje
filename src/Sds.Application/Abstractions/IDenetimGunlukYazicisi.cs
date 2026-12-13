namespace Sds.Application.Abstractions;

public record DenetimGirdisi(
    Guid? KullaniciId,
    string KullaniciEpostasi,
    string Islem,
    string VarlikTuru,
    Guid? VarlikId,
    string? Ozet,
    string? IpAdresi);

public interface IDenetimGunlukYazicisi
{
    Task YazAsync(DenetimGirdisi girdi, CancellationToken ct);
}
