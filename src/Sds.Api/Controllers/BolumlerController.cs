using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Organization;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/departments")]
public class BolumlerController(BolumServisi bolumler) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<BolumDto>>> Listele([FromQuery] Guid? fakulteId, CancellationToken ct) =>
        await bolumler.ListeleAsync(fakulteId, ct);

    [HttpPost]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<IActionResult> Olustur(BolumIstegi istek, CancellationToken ct)
    {
        var olusturulan = await bolumler.OlusturAsync(istek, ct);
        return Created($"/api/departments/{olusturulan.Id}", olusturulan);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<ActionResult<BolumDto>> Guncelle(Guid id, BolumIstegi istek, CancellationToken ct) =>
        await bolumler.GuncelleAsync(id, istek, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await bolumler.SilAsync(id, ct);
        return NoContent();
    }
}
