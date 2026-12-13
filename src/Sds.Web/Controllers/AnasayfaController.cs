using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Web.Models;
using Sds.Web.Infrastructure;

namespace Sds.Web.Controllers;

public class AnasayfaController(DersServisi dersler, SinavServisi sinavlar) : Controller
{
    /// <summary>Yönetici rolündekiler (Dekan, Bölüm Başkanı) için "verdiğim dersler" görünümünü tutan çerez.</summary>
    public const string OgretimGorunumCerezi = "sds_gorunum";

    public async Task<IActionResult> Liste(CancellationToken ct)
    {
        // Dekanlık ders görmez: açılış sayfası fakültenin genel bakışıdır.
        if (!User.DersKullanicisiMi() && User.DekanMi())
            return RedirectToAction("Fakulte", "KurumRaporlari");
        var dersListelemesi = await dersler.ListeleAsync(ct);
        var sinavListelemesi = await sinavlar.ListeleAsync(null, ct);
        if (User.HesapYoneticisiMi() && User.IsInRole(nameof(Sds.Core.Enums.KullaniciRolleri.OgretimElemani)) && Request.Cookies[OgretimGorunumCerezi] == "ogretim"
            && Guid.TryParse(User.FindFirst(Security.Talepler.Konu)?.Value, out var me))
        {
            dersListelemesi = dersListelemesi.Where(c => c.OgretimElemanlari.Any(i => i.KullaniciId == me)).ToList();
            var idler = dersListelemesi.Select(c => c.Id).ToHashSet();
            sinavListelemesi = sinavListelemesi.Where(e => idler.Contains(e.DersId)).ToList();
            ViewData["TeachingView"] = true;
        }
        return View(new PanoGorunumModeli(dersListelemesi, sinavListelemesi));
    }

    /// <summary>Dekan/Bölüm Başkanı: tüm dersler ile kendi verdiği dersler arasında geçiş.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult GorunumDegistir(bool ogretim)
    {
        if (ogretim)
            Response.Cookies.Append(OgretimGorunumCerezi, "ogretim", new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Request.IsHttps, MaxAge = TimeSpan.FromDays(180) });
        else
            Response.Cookies.Delete(OgretimGorunumCerezi);
        return RedirectToAction(nameof(Liste));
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
