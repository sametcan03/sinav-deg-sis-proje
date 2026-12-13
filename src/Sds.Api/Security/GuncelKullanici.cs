using System.Security.Claims;
using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Api.Security;

internal sealed class GuncelKullanici(IHttpContextAccessor erisimci) : IGuncelKullanici
{
    private ClaimsPrincipal? Kimlik => erisimci.HttpContext?.User;

    public Guid? KullaniciId =>
        Guid.TryParse(Kimlik?.FindFirst("sub")?.Value, out var id) ? id : null;

    public string? Eposta => Kimlik?.FindFirst("email")?.Value;

    public string? TamAd => Kimlik?.FindFirst("name")?.Value;

    public KullaniciRolleri Roller =>
        Kimlik?.FindAll("role").Aggregate(KullaniciRolleri.Yok,
            (toplam, talep) => Enum.TryParse<KullaniciRolleri>(talep.Value, out var rol) ? toplam | rol : toplam)
        ?? KullaniciRolleri.Yok;

    public bool SifreDegistirmesiGerekir => Kimlik?.FindFirst("pwd_change")?.Value == "true";

    public string? IpAdresi => erisimci.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
