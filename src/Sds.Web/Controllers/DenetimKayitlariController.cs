using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Audit;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>
/// İşlem (denetim) kayıtları, yalnızca okuma (yönerge §8): Dekanlık fakültesini, Bölüm Başkanlığı bölümünü, öğretim
/// elemanı kendisini ve yardımcılarını görür. Kapsam servistedir. Filtrelenen kayıtlar CSV olarak indirilir.
/// </summary>
[Authorize(Policy = Politikalar.KimligiDogrulanmis)]
public class DenetimKayitlariController(DenetimGunlukServisi denetim) : Controller
{
    // [FromQuery]: "Action" alanı aksi halde rota değerinden ("Index") bağlanır ve işlem filtresi hiç çalışmaz.
    public async Task<IActionResult> Liste([FromQuery] DenetimGunlukFiltresi filtre, CancellationToken ct) =>
        View(new DenetimGunlukListelemeGorunumModeli(filtre, await denetim.ListeleAsync(Sorgu(filtre), ct)));

    /// <summary>Filtreye uyan kayıtların CSV dökümü.</summary>
    public async Task<IActionResult> Indir([FromQuery] DenetimGunlukFiltresi filtre, CancellationToken ct) =>
        File(await denetim.CsvAsync(Sorgu(filtre), ct), "text/csv; charset=utf-8", $"islem-kayitlari-{DateTime.Now:yyyyMMdd-HHmm}.csv");

    private static DenetimGunlukSorgusu Sorgu(DenetimGunlukFiltresi filtre) =>
        new DenetimGunlukSorgusu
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

    public async Task<IActionResult> Ayrinti(long id, CancellationToken ct) => View(await denetim.GetirAsync(id, ct));
}
