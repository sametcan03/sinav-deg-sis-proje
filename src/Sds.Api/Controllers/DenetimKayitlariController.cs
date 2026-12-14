using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Audit;
using Sds.Application.Common;

namespace Sds.Api.Controllers;

/// <summary>
/// İşlem (denetim) kayıtları, yalnızca okuma (yönerge §8): Dekanlık fakültesini, Bölüm Başkanlığı bölümünü, öğretim
/// elemanı kendisini ve yardımcılarını görür.
/// </summary>
[ApiController]
[Route("api/audit-logs")]
[Authorize(Policy = Politikalar.KimligiDogrulanmis)]
public class DenetimKayitlariController(DenetimGunlukServisi denetim) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SayfaliSonuc<DenetimGunlukDto>>> Listele(
        [FromQuery] DenetimGunlukSorgusu sorgu, CancellationToken ct) =>
        await denetim.ListeleAsync(sorgu, ct);

    /// <summary>Filtreye uyan kayıtların CSV dökümü (sayfalamasız, en fazla 50.000 satır).</summary>
    [HttpGet("export")]
    public async Task<IActionResult> Indir([FromQuery] DenetimGunlukSorgusu sorgu, CancellationToken ct) =>
        File(await denetim.CsvAsync(sorgu, ct), "text/csv; charset=utf-8", "islem-kayitlari.csv");

    [HttpGet("{id:long}")]
    public async Task<ActionResult<DenetimGunlukDto>> Getir(long id, CancellationToken ct) =>
        await denetim.GetirAsync(id, ct);
}
