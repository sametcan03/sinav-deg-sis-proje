using Microsoft.AspNetCore.Mvc;
using Sds.Application.Outcomes;
using Sds.Core.Enums;

namespace Sds.Api.Controllers;

/// <summary>Derse ait öğrenme çıktıları. Okuma: dersi görebilen herkes. Değişiklik: derse atanmış öğretim elemanı.</summary>
[ApiController]
[Route("api/courses/{courseId:guid}/outcomes")]
public class CiktilarController(CiktiServisi ciktilar) : ControllerBase
{
    private const long EnFazlaIceAktarmaBaytlari = 10 * 1024 * 1024;

    [HttpGet]
    public async Task<ActionResult<List<OgrenmeCiktiDto>>> Listele(Guid dersId, CancellationToken ct) =>
        await ciktilar.ListeleAsync(dersId, ct);

    [HttpPost]
    public async Task<IActionResult> Olustur(Guid dersId, OgrenmeCiktiIstegi istek, CancellationToken ct)
    {
        var olusturulan = await ciktilar.OlusturAsync(dersId, istek, ct);
        return Created($"/api/courses/{dersId}/outcomes/{olusturulan.Id}", olusturulan);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<OgrenmeCiktiDto>> Guncelle(
        Guid dersId, Guid id, OgrenmeCiktiIstegi istek, CancellationToken ct) =>
        await ciktilar.GuncelleAsync(dersId, id, istek, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Sil(Guid dersId, Guid id, CancellationToken ct)
    {
        await ciktilar.SilAsync(dersId, id, ct);
        return NoContent();
    }

    /// <summary>Düz metinden toplu içe aktarma (satır başına bir kazanım).</summary>
    [HttpPost("import")]
    public async Task<ActionResult<CiktiIceAktarmaSonucDto>> IceAktar(
        Guid dersId, CiktiIceAktarmaIstegi istek, CancellationToken ct) =>
        await ciktilar.IceAktarAsync(dersId, istek, ct);

    /// <summary>PDF, DOCX ya da TXT dosyasından toplu içe aktarma (multipart, alan adı "file").</summary>
    [HttpPost("import-file")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(EnFazlaIceAktarmaBaytlari + 64 * 1024)]
    public async Task<ActionResult<CiktiIceAktarmaSonucDto>> DosyaIceAktar(
        Guid dersId, IFormFile dosya, [FromForm] bool degistirme, [FromForm] CiktiKaynagi kaynak, CancellationToken ct)
    {
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        return await ciktilar.DosyaIceAktarAsync(dersId, dosya.FileName, tampon.ToArray(), degistirme,
            kaynak == 0 ? CiktiKaynagi.Elle : kaynak, ct);
    }
}
