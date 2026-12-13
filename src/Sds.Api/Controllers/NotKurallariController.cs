using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Grading;

namespace Sds.Api.Controllers;

/// <summary>
/// Fakültenin sürümlü not kuralları (harf aralıkları, geçme notu, final alt sınırı, varsayılan ağırlık, çıktı
/// eşikleri). Dekanlık Yönetimi yeni sürüm yayımlar; sürüm yürürlük dönemi ve sonraki açık dönemlere uygulanır.
/// </summary>
[ApiController]
[Route("api/grading-rules")]
[Authorize(Policy = Politikalar.Dekan)]
public class NotKurallariController(NotKurallariServisi kurallar) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<NotlandirmaKuralSetDto>>> Listele(CancellationToken ct) =>
        await kurallar.ListeleAsync(ct);

    [HttpPost]
    public async Task<IActionResult> Yayinla(NotKurallariIstegi istek, CancellationToken ct)
    {
        var olusturulan = await kurallar.YayinlaAsync(istek, ct);
        return Created("/api/grading-rules", olusturulan);
    }
}
