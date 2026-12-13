using Microsoft.AspNetCore.Mvc;
using Sds.Application.Recovery;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>7.2 Bölüm ve fakülte raporları, tamamlanma takibi; 7.5 geri dönüşüm (silinenleri geri yükleme).</summary>
[ApiController]
[Route("api")]
public class OrganizasyonRaporlariController(OrganizasyonRaporServisi kurum, KurtarmaServisi kurtarma) : ControllerBase
{
    /// <summary>Bölüm raporu: Bölüm Başkanlığı kendi bölümü, Dekanlık fakültesindeki bölümler.</summary>
    [HttpGet("reports/department")]
    public async Task<ActionResult<OrganizasyonRaporDto>> Bolum(Guid? bolumId, Guid? donemId, CancellationToken ct) =>
        await kurum.BolumAsync(bolumId, donemId, ct);

    /// <summary>Fakülte raporu: Dekanlık Yönetimi.</summary>
    [HttpGet("reports/faculty")]
    public async Task<ActionResult<OrganizasyonRaporDto>> Fakulte(Guid? donemId, CancellationToken ct) =>
        await kurum.FakulteAsync(donemId, ct);

    /// <summary>6.2 Bölüm raporu dosyası: format pdf, excel ya da word.</summary>
    [HttpGet("reports/department/file")]
    public async Task<IActionResult> BolumDosyasi(Guid? bolumId, Guid? donemId, [FromQuery] string bicim,
        [FromServices] IRaporBelgeCizicisi belgeler, CancellationToken ct) =>
        BelgeDosyasi(belgeler, await kurum.BolumAsync(bolumId, donemId, ct), bicim);

    /// <summary>6.2 Fakülte raporu dosyası: format pdf, excel ya da word.</summary>
    [HttpGet("reports/faculty/file")]
    public async Task<IActionResult> FakulteDosyasi(Guid? donemId, [FromQuery] string bicim, [FromServices] IRaporBelgeCizicisi belgeler,
        CancellationToken ct) => BelgeDosyasi(belgeler, await kurum.FakulteAsync(donemId, ct), bicim);

    private FileContentResult BelgeDosyasi(IRaporBelgeCizicisi belgeler, OrganizasyonRaporDto rapor, string bicim)
    {
        var (baytlar, tur, ad) = RaporDosyasi.Ciz(belgeler, RaporBelgeleri.Organizasyon(RaporUstBilgiServisi.Organizasyon(rapor), rapor), bicim);
        return File(baytlar, tur, ad);
    }

    [HttpGet("recovery/deleted")]
    public async Task<ActionResult<List<SilinenOgeDto>>> Silinen(CancellationToken ct) => await kurtarma.SilinenAsync(ct);

    [HttpPost("recovery/courses/{id:guid}/restore")]
    public async Task<IActionResult> DersGeriYukle(Guid id, CancellationToken ct)
    {
        await kurtarma.DersGeriYukleAsync(id, ct);
        return NoContent();
    }

    [HttpPost("recovery/exams/{id:guid}/restore")]
    public async Task<IActionResult> SinavGeriYukle(Guid id, CancellationToken ct)
    {
        await kurtarma.SinavGeriYukleAsync(id, ct);
        return NoContent();
    }

    /// <summary>Bir puan değişikliğini geri alır (7.5 işlem geri alma).</summary>
    [HttpPost("exams/{sinavId:guid}/score-changes/{degisiklikId:guid}/undo")]
    public async Task<IActionResult> PuanDegisikligiGeriAl(Guid sinavId, Guid degisiklikId, CancellationToken ct)
    {
        await kurtarma.PuanDegisikligiGeriAlAsync(sinavId, degisiklikId, ct);
        return NoContent();
    }
}
