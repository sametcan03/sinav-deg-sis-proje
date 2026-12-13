using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Exams;

namespace Sds.Api.Controllers;

/// <summary>
/// Sınavlar. Okuma: dersi görebilen herkes. Değişiklik: derse atanmış öğretim elemanı
/// (servis katmanında kontrol edilir). Kilit açma ve arşivleme fakültenin Dekanlık Yönetiminde.
/// </summary>
[ApiController]
[Route("api/exams")]
public class SinavlarController(SinavServisi sinavlar) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<SinavDto>>> Listele([FromQuery] Guid? dersId, CancellationToken ct) =>
        await sinavlar.ListeleAsync(dersId, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SinavDto>> Getir(Guid id, CancellationToken ct) =>
        await sinavlar.GetirAsync(id, ct);

    [HttpPost]
    public async Task<IActionResult> Olustur(SinavOlusturmaIstegi istek, CancellationToken ct)
    {
        var olusturulan = await sinavlar.OlusturAsync(istek, ct);
        return Created($"/api/exams/{olusturulan.Id}", olusturulan);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SinavDto>> Guncelle(Guid id, SinavIstegi istek, CancellationToken ct) =>
        await sinavlar.GuncelleAsync(id, istek, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await sinavlar.SilAsync(id, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/questions")]
    public async Task<ActionResult<SinavDto>> SorularAyarla(Guid id, SinavSorulariIstegi istek, CancellationToken ct) =>
        await sinavlar.SorularAyarlaAsync(id, istek, ct);

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<SinavDto>> Tamamla(Guid id, CancellationToken ct) =>
        await sinavlar.TamamlaAsync(id, ct);

    [HttpPost("{id:guid}/reopen")]
    public async Task<ActionResult<SinavDto>> YenidenAc(Guid id, CancellationToken ct) =>
        await sinavlar.YenidenAcAsync(id, ct);

    [HttpPost("{id:guid}/lock")]
    public async Task<ActionResult<SinavDto>> Kilitle(Guid id, CancellationToken ct) =>
        await sinavlar.KilitleAsync(id, ct);

    [HttpPost("{id:guid}/unlock")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<ActionResult<SinavDto>> KilidiAc(Guid id, CancellationToken ct) =>
        await sinavlar.KilidiAcAsync(id, ct);

    [HttpPost("{id:guid}/archive")]
    [Authorize(Policy = Politikalar.Dekan)]
    public async Task<ActionResult<SinavDto>> Arsivle(Guid id, ArsivSinavIstegi istek, CancellationToken ct) =>
        await sinavlar.ArsivAsync(id, istek, ct);
}
