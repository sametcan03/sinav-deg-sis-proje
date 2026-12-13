using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Audit;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>Denetim kayıtları (yalnızca okuma): Dekanlık Yönetimi.</summary>
[Authorize(Policy = Politikalar.Dekan)]
public class DenetimKayitlariController(DenetimGunlukServisi denetim) : Controller
{
    // [FromQuery]: "Action" alanı aksi halde rota değerinden ("Index") bağlanır ve işlem filtresi hiç çalışmaz.
    public async Task<IActionResult> Dizin([FromQuery] DenetimGunlukFiltresi filtre, CancellationToken ct)
    {
        var sorgu = new DenetimGunlukSorgusu
        {
            KullaniciEpostasi = filtre.KullaniciEpostasi,
            Islem = filtre.Islem,
            VarlikTuru = filtre.VarlikTuru,
            VarlikId = filtre.VarlikId,
            // Tarih kutuları yerel gün verir; gün başı/sonu UTC'ye çevrilir.
            Kimden = filtre.Kimden?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime(),
            Kime = filtre.Kime?.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Local).ToUniversalTime(),
            Sayfa = Math.Max(1, filtre.Sayfa),
            SayfaBoyutu = 50
        };
        return View(new DenetimGunlukListelemeGorunumModeli(filtre, await denetim.ListeleAsync(sorgu, ct)));
    }

    public async Task<IActionResult> Ayrinti(long id, CancellationToken ct) => View(await denetim.GetirAsync(id, ct));
}
