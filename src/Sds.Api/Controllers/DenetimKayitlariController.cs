using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Audit;
using Sds.Application.Common;

namespace Sds.Api.Controllers;

/// <summary>Denetim kayıtları: yalnızca okuma. Dekanlık Yönetimi görebilir.</summary>
[ApiController]
[Route("api/audit-logs")]
[Authorize(Policy = Politikalar.Dekan)]
public class DenetimKayitlariController(DenetimGunlukServisi denetim) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SayfaliSonuc<DenetimGunlukDto>>> Listele(
        [FromQuery] DenetimGunlukSorgusu sorgu, CancellationToken ct) =>
        await denetim.ListeleAsync(sorgu, ct);

    [HttpGet("{id:long}")]
    public async Task<ActionResult<DenetimGunlukDto>> Getir(long id, CancellationToken ct) =>
        await denetim.GetirAsync(id, ct);
}
