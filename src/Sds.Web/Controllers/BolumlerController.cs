using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;
using Sds.Application.Organization;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

[Authorize(Policy = Politikalar.Dekan)]
/// <summary>Bölümler: Dekanlık Yönetimi kendi fakültesinin bölümlerini tanımlar ve düzenler.</summary>
public class BolumlerController(BolumServisi bolumler, FakulteServisi fakulteler, KurumKapsami kurum) : Controller
{
    public async Task<IActionResult> Liste(CancellationToken ct)
    {
        var (benim, listeleme) = await BenimFakulteAsync(ct);
        return View(new BolumlerGorunumModeli(await bolumler.ListeleAsync(benim, ct), listeleme, benim));
    }

    [HttpPost]
    public async Task<IActionResult> Olustur(BolumIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var (benim, listeleme) = await BenimFakulteAsync(ct);
            return View(nameof(Liste), new BolumlerGorunumModeli(await bolumler.ListeleAsync(benim, ct), listeleme, benim));
        }
        var olusturulan = await bolumler.OlusturAsync(istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"\"{olusturulan.Ad}\" eklendi.");
        return RedirectToAction(nameof(Liste));
    }

    public async Task<IActionResult> Duzenle(Guid id, CancellationToken ct) =>
        View(new BolumDuzenlemeGorunumModeli(
            (await bolumler.ListeleAsync(null, ct)).FirstOrDefault(d => d.Id == id) ?? throw new BulunamadiHatasi("Bölüm bulunamadı."),
            (await BenimFakulteAsync(ct)).Fakulteler));

    [HttpPost]
    public async Task<IActionResult> Duzenle(Guid id, BolumIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(new BolumDuzenlemeGorunumModeli(new BolumDto(id, istek.FakulteId, "", istek.Ad), (await BenimFakulteAsync(ct)).Fakulteler));
        await bolumler.GuncelleAsync(id, istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Bölüm güncellendi.");
        return RedirectToAction(nameof(Liste));
    }

    [HttpPost]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await bolumler.SilAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Bölüm silindi.");
        return RedirectToAction(nameof(Liste));
    }

    /// <summary>Dekanlığın fakültesi (seçimlerde yalnızca o görünür).</summary>
    private async Task<(Guid? FakulteId, List<FakulteDto> Fakulteler)> BenimFakulteAsync(CancellationToken ct)
    {
        var benim = (await kurum.BenAsync(ct)).FakulteId;
        return (benim, (await fakulteler.ListeleAsync(ct)).Where(f => f.Id == benim).ToList());
    }
}
