using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Terms;

namespace Sds.Api.Controllers;

/// <summary>Akademik dönemler. Listeyi herkes görür; açma, kapatma, yeniden açma ve arşivleme Dekanlıktadır.</summary>
[ApiController]
[Route("api/terms")]
public class AkademikDonemlerController(AkademikDonemServisi donemler) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AkademikDonemDto>>> Listele(CancellationToken ct) =>
        await donemler.ListeleAsync(ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AkademikDonemDto>> Getir(Guid id, CancellationToken ct) =>
        await donemler.GetirAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<IActionResult> Olustur(AkademikDonemIstegi istek, CancellationToken ct)
    {
        var olusturulan = await donemler.OlusturAsync(istek, ct);
        return Created($"/api/terms/{olusturulan.Id}", olusturulan);
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<ActionResult<AkademikDonemDto>> Kapat(Guid id, CancellationToken ct) =>
        await donemler.KapatAsync(id, ct);

    [HttpPost("{id:guid}/reopen")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<ActionResult<AkademikDonemDto>> YenidenAc(Guid id, CancellationToken ct) =>
        await donemler.YenidenAcAsync(id, ct);

    [HttpPost("{id:guid}/archive")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<ActionResult<AkademikDonemDto>> Arsivle(Guid id, CancellationToken ct) =>
        await donemler.ArsivAsync(id, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await donemler.SilAsync(id, ct);
        return NoContent();
    }
}
