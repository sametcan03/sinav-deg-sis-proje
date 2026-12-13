using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;
using Sds.Application.Organization;
using Sds.Web.Infrastructure;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Fakülteler kurulumda oluşur; Dekanlık Yönetimi kendi fakültesinin adını düzenler.</summary>
[Authorize(Policy = Politikalar.Dekan)]
public class FakultelerController(FakulteServisi fakulteler) : Controller
{
    public async Task<IActionResult> Liste(CancellationToken ct) => View(await fakulteler.ListeleAsync(ct));

    public async Task<IActionResult> Duzenle(Guid id, CancellationToken ct)
    {
        var fakulte = (await fakulteler.ListeleAsync(ct)).FirstOrDefault(f => f.Id == id) ?? throw new BulunamadiHatasi("Fakülte bulunamadı.");
        if (!fakulte.BenimMi)
            throw new YasakHatasi("Fakülte adını yalnızca fakültenin Dekanlık Yönetimi değiştirir; bu fakülte sizin fakülteniz değil.");
        return View(fakulte);
    }

    [HttpPost]
    public async Task<IActionResult> Duzenle(Guid id, FakulteIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(new FakulteDto(id, istek.Ad, true));
        await fakulteler.GuncelleAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Fakülte güncellendi.");
        return RedirectToAction(nameof(Liste));
    }
}
