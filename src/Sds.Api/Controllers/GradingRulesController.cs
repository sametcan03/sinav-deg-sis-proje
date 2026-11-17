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
[Authorize(Policy = Policies.Dean)]
public class GradingRulesController(GradingRulesService rules) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<GradingRuleSetDto>>> List(CancellationToken ct) =>
        await rules.ListAsync(ct);

    [HttpPost]
    public async Task<IActionResult> Publish(GradingRulesRequest request, CancellationToken ct)
    {
        var created = await rules.PublishAsync(request, ct);
        return Created("/api/grading-rules", created);
    }
}
