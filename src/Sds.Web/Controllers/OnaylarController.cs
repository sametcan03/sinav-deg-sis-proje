using Microsoft.AspNetCore.Mvc;
using Sds.Application.Approvals;
using Sds.Application.Courses;
using Sds.Application.OpticalTemplates;
using Sds.Application.Terms;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;

namespace Sds.Web.Controllers;

/// <summary>
/// Onay sayfası: yetkiliye düşen talepler (ders açma → Bölüm Başkanlığı, optik form → Dekanlık) ve kullanıcının
/// kendi talepleri. Talep formları mevcut ders/şablon formlarını kullanır.
/// </summary>
public class OnaylarController(OnayServisi onaylar, IServiceProvider servisler) : Controller
{
    public async Task<IActionResult> Dizin(string? sekme, CancellationToken ct)
    {
        var kararVermeYetkisi = User.DekanMi() || User.BolumBaskaniMi();
        var gelenKutusu = kararVermeYetkisi ? await onaylar.GelenKutusuAsync(false, ct) : [];
        var benim = await onaylar.BenimAsync(ct);
        sekme = sekme is "mine" or "inbox" ? sekme : kararVermeYetkisi && (gelenKutusu.Any(r => r.KararVermeYetkisi) || benim.Count == 0) ? "inbox" : "mine";
        return View(new OnaylarSayfaGorunumModeli(gelenKutusu, benim, kararVermeYetkisi, sekme));
    }

    [HttpPost]
    public async Task<IActionResult> Onayla(Guid id, CancellationToken ct)
    {
        var r = await onaylar.OnaylaAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Talep onaylandı: {r.Baslik}.");
        return RedirectToAction(nameof(Dizin), new { sekme = "inbox" });
    }

    [HttpPost]
    public async Task<IActionResult> Reddet(Guid id, string? gerekce, CancellationToken ct)
    {
        var r = await onaylar.ReddetAsync(id, gerekce, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Talep reddedildi: {r.Baslik}.");
        return RedirectToAction(nameof(Dizin), new { sekme = "inbox" });
    }

    [HttpPost]
    public async Task<IActionResult> IptalEt(Guid id, CancellationToken ct)
    {
        var r = await onaylar.IptalEtAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Talep geri çekildi: {r.Baslik}.");
        return RedirectToAction(nameof(Dizin), new { sekme = "mine" });
    }

    // ---------- Ders açma talebi ----------

    public async Task<IActionResult> IstekDersi(CancellationToken ct) => View("../Courses/Form", await DersFormuAsync(null, ct));

    [HttpPost]
    public async Task<IActionResult> IstekDersi(DersIstegi istek, string? istekNotu, CancellationToken ct)
    {
        ModelState.Remove(nameof(DersIstegi.BolumId));
        if (!ModelState.IsValid)
            return View("../Courses/Form", await DersFormuAsync(istek, ct));
        var r = await onaylar.IstekDersiAsync(istek, istekNotu, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Ders açma talebi Bölüm Başkanlığının onayına gönderildi: {r.Baslik}.");
        return RedirectToAction(nameof(Dizin), new { sekme = "mine" });
    }

    // ---------- Optik form talebi ----------

    public async Task<IActionResult> IstekOptik(Guid? sablonId, CancellationToken ct)
    {
        var sablon = sablonId is { } id ? await servisler.GetRequiredService<OptikSablonServisi>().GetirAsync(id, ct) : null;
        OptikIstekGorunumuAyarla(sablonId);
        return View("../OpticalTemplates/Form", new OptikSablonFormGorunumModeli(sablon));
    }

    [HttpPost]
    public async Task<IActionResult> IstekOptik(Guid? sablonId, OptikSablonIstegi istek, string? istekNotu, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var sablon = sablonId is { } id ? await servisler.GetRequiredService<OptikSablonServisi>().GetirAsync(id, ct) : null;
            OptikIstekGorunumuAyarla(sablonId);
            return View("../OpticalTemplates/Form", new OptikSablonFormGorunumModeli(sablon, istek));
        }
        var r = await onaylar.IstekOptikSablonAsync(sablonId, istek, istekNotu, ct);
        TempData.Bildirim(BildirimCesiti.Basari, $"Optik form talebi Dekanlığın onayına gönderildi: {r.Baslik}.");
        return RedirectToAction(nameof(Dizin), new { sekme = "mine" });
    }

    private void OptikIstekGorunumuAyarla(Guid? sablonId)
    {
        ViewData["RequestMode"] = true;
        ViewData["FormController"] = "Approvals";
        ViewData["FormAction"] = "RequestOptical";
        ViewData["FormRouteTemplateId"] = sablonId;
    }

    private async Task<DersFormGorunumModeli> DersFormuAsync(DersIstegi? gonderilen, CancellationToken ct)
    {
        ViewData["RequestMode"] = true;
        ViewData["FormController"] = "Approvals";
        ViewData["FormAction"] = "RequestCourse";
        var donemler = (await servisler.GetRequiredService<AkademikDonemServisi>().ListeleAsync(ct))
            .Where(t => t.Durum == nameof(DonemDurumu.Acik)).ToList();
        return new DersFormGorunumModeli(null, [], donemler, gonderilen);
    }
}
