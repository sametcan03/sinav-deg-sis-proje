using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.OpticalTemplates;

namespace Sds.Api.Controllers;

/// <summary>Optik okuyucu şablonları. Okuma ve önizleme: giriş yapmış herkes (yalnızca aktifler). Yönetim: Dekanlık Yönetimi.</summary>
[ApiController]
[Route("api/optical-templates")]
public class OptikSablonlarController(OptikSablonServisi sablonlar) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<OptikSablonDto>>> Listele(CancellationToken ct) =>
        await sablonlar.ListeleAsync(ct);

    /// <summary>Şablonun bütün sürümleri (3.5).</summary>
    [HttpGet("{id:guid}/versions")]
    public async Task<ActionResult<List<Sds.Application.Common.SurumDto>>> Surumler(Guid id, CancellationToken ct) =>
        await sablonlar.SurumlerAsync(id, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OptikSablonDto>> Getir(Guid id, CancellationToken ct) =>
        await sablonlar.GetirAsync(id, ct);

    [HttpPost("{id:guid}/preview")]
    public async Task<ActionResult<List<OptikOnizlemeSatirDto>>> Onizleme(
        Guid id, OptikOnizlemeIstegi istek, CancellationToken ct) =>
        await sablonlar.OnizlemeAsync(id, istek, ct);

    [HttpPost]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<IActionResult> Olustur(OptikSablonIstegi istek, CancellationToken ct)
    {
        var olusturulan = await sablonlar.OlusturAsync(istek, ct);
        return Created($"/api/optical-templates/{olusturulan.Id}", olusturulan);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<ActionResult<OptikSablonDto>> Guncelle(
        Guid id, OptikSablonIstegi istek, CancellationToken ct) =>
        await sablonlar.GuncelleAsync(id, istek, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await sablonlar.SilAsync(id, ct);
        return NoContent();
    }
}
