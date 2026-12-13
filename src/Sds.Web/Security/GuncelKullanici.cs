using System.Security.Claims;
using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Web.Security;

/// <summary>Oturum çerezindeki kullanıcı. Claim adları API'deki JWT ile aynıdır.</summary>
internal sealed class GuncelKullanici(IHttpContextAccessor erisimci) : IGuncelKullanici
{
    private ClaimsPrincipal? Kimlik => erisimci.HttpContext?.User;

    public Guid? KullaniciId =>
        Guid.TryParse(Kimlik?.FindFirst(Talepler.Konu)?.Value, out var id) ? id : null;

    public string? Eposta => Kimlik?.FindFirst(Talepler.Eposta)?.Value;

    public string? TamAd => Kimlik?.FindFirst(Talepler.Ad)?.Value;

    public KullaniciRolleri Roller =>
        Kimlik?.FindAll(Talepler.Rol).Aggregate(KullaniciRolleri.Yok,
            (toplam, talep) => Enum.TryParse<KullaniciRolleri>(talep.Value, out var rol) ? toplam | rol : toplam)
        ?? KullaniciRolleri.Yok;

    public bool SifreDegistirmesiGerekir => Kimlik?.FindFirst(Talepler.SifreDegisikligi)?.Value == "true";

    public string? IpAdresi => erisimci.HttpContext?.Connection.RemoteIpAddress?.ToString();
}

public static class Talepler
{
    public const string Konu = "sub";
    public const string Eposta = "email";
    public const string Ad = "name";
    public const string Rol = "role";
    public const string SifreDegisikligi = "pwd_change";
    public const string Damga = "stamp";
}
