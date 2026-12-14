using System.Security.Claims;
using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Web.Security;

/// <summary>Oturum çerezindeki kullanıcı. Claim adları API'deki JWT ile aynıdır.</summary>
internal sealed class GuncelKullanici(IHttpContextAccessor erisimci, IConfiguration ayar) : IGuncelKullanici
{
    /// <summary>Kurulum sorumlusunun yönettiği fakülteyi tutan çerez.</summary>
    public const string SeciliFakulteCerezi = "sds_fakulte";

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

    /// <summary>Seed:AdminEmail ve Auth:SystemAdmins adresleri tüm fakülteleri yönetir (Dekanlık rolüyle).</summary>
    public bool TumFakultelerMi => Eposta is { } e && KurulumSorumlulari(ayar).Contains(e.Trim().ToLowerInvariant());

    public Guid? SeciliFakulteId =>
        TumFakultelerMi && Guid.TryParse(erisimci.HttpContext?.Request.Cookies[SeciliFakulteCerezi], out var id) ? id : null;

    public static HashSet<string> KurulumSorumlulari(IConfiguration ayar) =>
        ayar.GetSection("Auth:SystemAdmins").Get<string[]>()?.Append(ayar["Seed:AdminEmail"])
            .Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a!.Trim().ToLowerInvariant()).ToHashSet()
        ?? (string.IsNullOrWhiteSpace(ayar["Seed:AdminEmail"]) ? [] : [ayar["Seed:AdminEmail"]!.Trim().ToLowerInvariant()]);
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
