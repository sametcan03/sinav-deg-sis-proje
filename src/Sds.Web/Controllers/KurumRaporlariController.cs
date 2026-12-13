using Microsoft.AspNetCore.Mvc;
using Sds.Application.Recovery;
using Sds.Application.Reports;
using Sds.Web.Infrastructure;

namespace Sds.Web.Controllers;

/// <summary>7.2 Bölüm/fakülte raporları ve tamamlanma takibi; 7.5 geri dönüşüm ve işlem geri alma.</summary>
public class KurumRaporlariController(OrganizasyonRaporServisi kurum, KurtarmaServisi kurtarma) : Controller
{
    public async Task<IActionResult> Bolum(Guid? bolumId, Guid? donemId, CancellationToken ct) =>
        View("Organization", await kurum.BolumAsync(bolumId, donemId, ct));

    public async Task<IActionResult> Fakulte(Guid? donemId, CancellationToken ct) =>
        View("Organization", await kurum.FakulteAsync(donemId, ct));

    /// <summary>6.2 Bölüm/fakülte raporu (PDF, Excel, Word); değerler ekrandakiyle aynı.</summary>
    public async Task<IActionResult> BolumDosyasi(Guid? bolumId, Guid? donemId, string bicim, [FromServices] IRaporBelgeCizicisi cizici,
        CancellationToken ct) => BelgeDosyasi(cizici, await kurum.BolumAsync(bolumId, donemId, ct), bicim);

    public async Task<IActionResult> FakulteDosyasi(Guid? donemId, string bicim, [FromServices] IRaporBelgeCizicisi cizici, CancellationToken ct) =>
        BelgeDosyasi(cizici, await kurum.FakulteAsync(donemId, ct), bicim);

    private FileContentResult BelgeDosyasi(IRaporBelgeCizicisi cizici, OrganizasyonRaporDto rapor, string bicim)
    {
        var (baytlar, tur, ad) = RaporDosyasi.Ciz(cizici, RaporBelgeleri.Organizasyon(RaporUstBilgiServisi.Organizasyon(rapor), rapor), bicim);
        return File(baytlar, tur, ad);
    }

    public async Task<IActionResult> GeriDonusum(CancellationToken ct) => View(await kurtarma.SilinenAsync(ct));

    [HttpPost]
    public async Task<IActionResult> GeriYukle(Guid id, string cesit, CancellationToken ct)
    {
        if (cesit == "Course")
            await kurtarma.DersGeriYukleAsync(id, ct);
        else
            await kurtarma.SinavGeriYukleAsync(id, ct);
        TempData.Bildirim(BildirimCesiti.Basari, cesit == "Course" ? "Ders geri yüklendi." : "Sınav geri yüklendi.");
        return RedirectToAction(nameof(GeriDonusum));
    }

    [HttpPost]
    public async Task<IActionResult> PuanGeriAl(Guid sinavId, Guid degisiklikId, CancellationToken ct)
    {
        await kurtarma.PuanDegisikligiGeriAlAsync(sinavId, degisiklikId, ct);
        TempData.Bildirim(BildirimCesiti.Basari, "Puan değişikliği geri alındı.");
        return RedirectToAction("History", "Exams", new { id = sinavId });
    }
}
