using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Organization;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/faculties")]
// Fakülteler kurulumda oluşur (yönergede fakülte tanımlayan rol yok); Dekanlık kendi fakültesinin adını düzenler.
public class FakultelerController(FakulteServisi fakulteler) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<FakulteDto>>> Listele(CancellationToken ct) =>
        await fakulteler.ListeleAsync(ct);

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<ActionResult<FakulteDto>> Guncelle(Guid id, FakulteIstegi istek, CancellationToken ct) =>
        await fakulteler.GuncelleAsync(id, istek, ct);
}
