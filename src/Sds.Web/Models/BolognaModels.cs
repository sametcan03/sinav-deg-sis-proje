using Sds.Application.Bologna;
using Sds.Application.Organization;
using Sds.Application.Terms;

namespace Sds.Web.Models;

public record BolognaFormGorunumModeli(List<BolumDto> Bolumler, List<AkademikDonemDto> AcikDonemler);

/// <param name="Data">Onayda aynı dosyanın yeniden gönderilmesi için Base64 içerik.</param>
public record BolognaOnizlemeGorunumModeli(BolognaOnizlemeDto Onizleme, string DosyaAdi, string Veri);
