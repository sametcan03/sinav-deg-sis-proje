using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Web.Models;
using Sds.Web.Infrastructure;

namespace Sds.Web.Controllers;

public class AnasayfaController(DersServisi dersler, SinavServisi sinavlar) : Controller
{
    public async Task<IActionResult> Liste(CancellationToken ct)
    {
        var panel = Paneller.Secili(HttpContext);
        if (panel is null)
            return Paneller.Kullanilabilir(User).Count > 1 ? RedirectToAction(nameof(PanelSec)) : RedirectToAction("Durum", new { id = 403 });
        // Dekanlık ders görmez: açılış sayfası fakültenin genel bakışıdır.
        if (panel == PanelTuru.Dekanlik)
            return RedirectToAction("Fakulte", "KurumRaporlari");

        var dersListelemesi = await dersler.ListeleAsync(ct);
        var sinavListelemesi = await sinavlar.ListeleAsync(null, ct);
        // Öğretim elemanı panelinde yalnız atandığı dersler; bölüm başkanlığı panelinde bölümün bütün dersleri.
        if (panel == PanelTuru.OgretimElemani && Guid.TryParse(User.FindFirst(Security.Talepler.Konu)?.Value, out var me))
        {
            dersListelemesi = dersListelemesi.Where(c => c.OgretimElemanlari.Any(i => i.KullaniciId == me)).ToList();
            var idler = dersListelemesi.Select(c => c.Id).ToHashSet();
            sinavListelemesi = sinavListelemesi.Where(e => idler.Contains(e.DersId)).ToList();
        }
        ViewData["Panel"] = panel;
        return View(new PanoGorunumModeli(dersListelemesi, sinavListelemesi));
    }

    /// <summary>Birden çok rolü olan kullanıcı çalışacağı paneli seçer.</summary>
    public IActionResult PanelSec(string? donusUrl)
    {
        var liste = Paneller.Kullanilabilir(User);
        if (liste.Count <= 1)
            return RedirectToAction(nameof(Liste));
        ViewData["DonusUrl"] = donusUrl;
        return View(liste);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult PanelSec(PanelTuru panel, string? donusUrl)
    {
        if (!Paneller.Kullanilabilir(User).Contains(panel))
            return RedirectToAction(nameof(PanelSec));
        Paneller.Sec(Response, panel, Request.IsHttps);
        return Url.IsLocalUrl(donusUrl) ? Redirect(donusUrl) : RedirectToAction(nameof(Liste));
    }

    [AllowAnonymous]
    public IActionResult Durum(int id)
    {
        Response.StatusCode = id;
        var mesaj = id switch
        {
            404 => "Aradığınız sayfa bulunamadı.",
            403 => "Bu sayfayı görüntüleme yetkiniz yok.",
            429 => "Çok fazla istek gönderildi. Lütfen biraz bekleyin.",
            _ => "İstek tamamlanamadı."
        };
        return View("Hata", new HataGorunumModeli(id, mesaj));
    }

    [AllowAnonymous]
    public IActionResult Hata() =>
        View(new HataGorunumModeli(500, "Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin."));
}
