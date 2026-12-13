using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Grading;
using Sds.Application.Terms;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Not kuralları: Dekanlık Yönetimi yeni sürüm yayımlar; geçmiş sürümler ve bağlı dönemler görünür.</summary>
[Authorize(Policy = Politikalar.Dekan)]
public class NotKurallariController(NotKurallariServisi kurallar, AkademikDonemServisi donemler) : Controller
{
    public async Task<IActionResult> Dizin(CancellationToken ct) => View(await ModelAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Yayinla(NotKurallariIstegi istek, Dictionary<string, int>? planAgirliklari,
        Dictionary<string, int>? planSayilari, CancellationToken ct)
    {
        // Boş bırakılan harf satırları gönderilmiş sayılmaz; aralıkların kuralları serviste doğrulanır.
        foreach (var anahtar in ModelState.Keys.Where(k => k.StartsWith("LetterGrades[")).ToList())
            ModelState.Remove(anahtar);
        istek = new NotKurallariIstegi
        {
            HarfNotlari = istek.HarfNotlari.Where(b => !string.IsNullOrWhiteSpace(b.Harf)).ToList(),
            GecenHarf = istek.GecenHarf, GecenPuan = istek.GecenPuan, EnAzFinalPuani = istek.EnAzFinalPuani,
            VarsayilanVizeAgirligi = planAgirliklari?.GetValueOrDefault("Vize") ?? istek.VarsayilanVizeAgirligi,
            VarsayilanPlan = planAgirliklari is { Count: > 0 }
                ? planAgirliklari.Select(w => new Sds.Application.Reports.PlanOgeDto(w.Key, w.Value, planSayilari?.GetValueOrDefault(w.Key, 1) ?? 1)).ToList()
                : null,
            CiktiZayifEsik = istek.CiktiZayifEsik,
            CiktiIyiEsik = istek.CiktiIyiEsik, KaynakDonemId = istek.KaynakDonemId, Not = istek.Not,
            GecerliTarih = istek.GecerliTarih
        };
        if (!ModelState.IsValid)
            return View(nameof(Dizin), await ModelAsync(ct, istek));
        var olusturulan = await kurallar.YayinlaAsync(istek, ct);
        TempData.Bildirim(BildirimCesiti.Basari,
            $"Not kuralları {olusturulan.Surum}. sürüm yayımlandı; {olusturulan.Donemler.Count} açık döneme uygulandı.");
        return RedirectToAction(nameof(Dizin));
    }

    private async Task<NotKurallariGorunumModeli> ModelAsync(CancellationToken ct, NotKurallariIstegi? gonderilen = null) =>
        new(await kurallar.ListeleAsync(ct),
            (await donemler.ListeleAsync(ct)).Where(t => t.Durum == nameof(DonemDurumu.Acik)).ToList(),
            gonderilen);
}
