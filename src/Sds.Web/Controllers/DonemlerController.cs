using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;
using Sds.Application.Terms;
using Sds.Web.Infrastructure;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Akademik dönemler: Dekanlık açar, kapatır, yeniden açar, arşivler.</summary>
[Authorize(Policy = Politikalar.Dekan)]
public class DonemlerController(AkademikDonemServisi donemler) : Controller
{
    public async Task<IActionResult> Liste(CancellationToken ct) => View(await donemler.ListeleAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Olustur(AkademikDonemIstegi istek, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(nameof(Liste), await donemler.ListeleAsync(ct));
        var olusturulan = await donemler.OlusturAsync(istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{Baslik(olusturulan)} dönemi açıldı.");
        return RedirectToAction(nameof(Liste));
    }

    [HttpPost]
    public async Task<IActionResult> Kapat(Guid id, CancellationToken ct)
    {
        var donem = await donemler.KapatAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{Baslik(donem)} dönemi kapatıldı; derslerin verileri artık değiştirilemez.");
        return RedirectToAction(nameof(Liste));
    }

    [HttpPost]
    public async Task<IActionResult> YenidenAc(Guid id, CancellationToken ct)
    {
        var donem = await donemler.YenidenAcAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{Baslik(donem)} dönemi yeniden açıldı.");
        return RedirectToAction(nameof(Liste));
    }

    [HttpPost]
    public async Task<IActionResult> Arsivle(Guid id, CancellationToken ct)
    {
        var donem = await donemler.ArsivAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"{Baslik(donem)} dönemi arşivlendi.");
        return RedirectToAction(nameof(Liste));
    }

    [HttpPost]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await donemler.SilAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Dönem silindi.");
        return RedirectToAction(nameof(Liste));
    }

    private static string Baslik(AkademikDonemDto t) => $"{t.Yil} {Ui.Donem(t.Sezon)}";
}
