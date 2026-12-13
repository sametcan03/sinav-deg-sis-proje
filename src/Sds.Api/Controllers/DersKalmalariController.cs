using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;

namespace Sds.Api.Controllers;

/// <summary>
/// Devamsızlık / imza eksikliği nedeniyle dersten kalma işaretleri. Devamsızlık sistemi bağlandığında toplu aktarım
/// (<c>POST .../attendance-failures/import</c>) bu listeyi doldurur. Yazma: dersin sorumlu öğretim elemanı.
/// </summary>
[ApiController]
[Route("api/courses/{courseId:guid}/attendance-failures")]
public class DersKalmalariController(DersBasarisizlikServisi basarisizliklar) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DersBasarisizlikDto>>> Listele(Guid dersId, CancellationToken ct) =>
        await basarisizliklar.ListeleAsync(dersId, ct);

    [HttpPost]
    public async Task<ActionResult<DersBasarisizlikDto>> Isaretle(Guid dersId, DersBasarisizlikIstegi istek, CancellationToken ct) =>
        await basarisizliklar.IsaretleAsync(dersId, istek, ct);

    [HttpPost("import")]
    public async Task<ActionResult<DersBasarisizlikIceAktarmaSonucDto>> IceAktar(Guid dersId, DersBasarisizlikIceAktarmaIstegi istek, CancellationToken ct) =>
        await basarisizliklar.IceAktarAsync(dersId, istek, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Kaldir(Guid dersId, Guid id, CancellationToken ct)
    {
        await basarisizliklar.KaldirAsync(dersId, id, ct);
        return NoContent();
    }
}
