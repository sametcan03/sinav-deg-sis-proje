using Microsoft.AspNetCore.Mvc;
using Sds.Application.Mapping;

namespace Sds.Api.Controllers;

/// <summary>
/// Sınav kağıdı ve soru – öğrenme çıktısı eşleştirmesi. Okuma: sınavı görebilen herkes.
/// Değişiklik: derse atanmış öğretim elemanı.
/// </summary>
[ApiController]
[Route("api/exams/{examId:guid}")]
public class SinavCiktilariController(SinavKagitServisi kagitlar, CiktiEslestirmeServisi eslestirme) : ControllerBase
{
    // ---------- Sınav kağıdı ----------

    [HttpGet("paper")]
    public async Task<ActionResult<SinavKagitDto>> KagitGetir(Guid sinavId, CancellationToken ct) =>
        await kagitlar.GetirAsync(sinavId, ct);

    /// <summary>PDF, DOCX ya da TXT sınav kağıdı yükler (multipart, alan adı "file").</summary>
    [HttpPost("paper")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SinavKagitServisi.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<ActionResult<SinavKagitDto>> KagitDosyaYukle(Guid sinavId, IFormFile dosya, CancellationToken ct)
    {
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        return await kagitlar.DosyaYukleAsync(sinavId, dosya.FileName, tampon.ToArray(), ct);
    }

    /// <summary>Sınav kağıdını düz metin olarak kaydeder.</summary>
    [HttpPut("paper/text")]
    public async Task<ActionResult<SinavKagitDto>> KagitMetniAyarla(Guid sinavId, SinavKagitMetinIstegi istek, CancellationToken ct) =>
        await kagitlar.MetinAyarlaAsync(sinavId, istek, ct);

    [HttpDelete("paper")]
    public async Task<IActionResult> KagitSil(Guid sinavId, CancellationToken ct)
    {
        await kagitlar.SilAsync(sinavId, ct);
        return NoContent();
    }

    // ---------- Eşleştirme ----------

    [HttpGet("outcome-mapping")]
    public async Task<ActionResult<SinavEslestirmeDto>> EslestirmeGetir(Guid sinavId, CancellationToken ct) =>
        await eslestirme.GetirAsync(sinavId, ct);

    /// <summary>Yapay zekadan soru – kazanım önerisi alır (öneriler onay bekler).</summary>
    [HttpPost("outcome-mapping/suggest")]
    public async Task<ActionResult<SinavEslestirmeDto>> Oner(Guid sinavId, EslestirmeOnermeIstegi? istek, CancellationToken ct) =>
        await eslestirme.OnerAsync(sinavId, istek ?? new EslestirmeOnermeIstegi(), ct);

    [HttpPost("outcome-mapping/approve-all")]
    public async Task<ActionResult<SinavEslestirmeDto>> TumOnayla(Guid sinavId, CancellationToken ct) =>
        await eslestirme.TumOnaylaAsync(sinavId, ct);

    /// <summary>Tek bir öneriyi kabul eder (accept=true) ya da siler (accept=false).</summary>
    [HttpPost("questions/{number:int}/outcomes/{outcomeId:guid}/decision")]
    public async Task<ActionResult<SinavEslestirmeDto>> OneriKararVer(
        Guid sinavId, int numara, Guid ciktiId, [FromQuery] bool kabulEtme, CancellationToken ct) =>
        await eslestirme.OneriKararVerAsync(sinavId, numara, ciktiId, kabulEtme, ct);

    [HttpPut("questions/{number:int}/outcomes")]
    public async Task<ActionResult<SinavEslestirmeDto>> SoruCiktilariAyarla(
        Guid sinavId, int numara, SoruCiktilariIstegi istek, CancellationToken ct) =>
        await eslestirme.SoruCiktilariAyarlaAsync(sinavId, numara, istek, ct);
}
