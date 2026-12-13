using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Entities;

namespace Sds.Application.Exams;

/// <summary>
/// Sınava erişim kuralı: sınav, dersi görülebiliyorsa görülür; yalnızca derse atanmış
/// öğretim elemanı değiştirebilir. Sınava bağlı tüm servisler (anahtar, optik, sonuç, rapor) buradan geçer.
/// </summary>
public class SinavErisimi(IUygulamaDbBaglami db, DersKapsami kapsam, KurumKapsami kurum)
{
    public async Task<IQueryable<Sinav>> GorunurSinavlarAsync(CancellationToken ct)
    {
        var gorunurDersler = await kapsam.GorunurDerslerAsync(ct);
        return db.Sinavlar.AsNoTracking().Where(e => gorunurDersler.Any(c => c.Id == e.DersId));
    }

    /// <summary>Görünmüyorsa 404. Dönen sınav izlenmez (salt okuma).</summary>
    public async Task<Sinav> GorunurGetirAsync(Guid id, CancellationToken ct)
    {
        var sinavlar = await GorunurSinavlarAsync(ct);
        return await sinavlar.FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new BulunamadiHatasi("Sınav bulunamadı.");
    }

    /// <summary>Görünür değilse 404, görünür ama yönetilemiyorsa 403. Dönen sınav izlenir.</summary>
    public async Task<Sinav> YonetilebilirGetirAsync(Guid id, CancellationToken ct)
    {
        // Kapsam sorgusu AsNoTracking; aynı sorguya katılırsa sınav da izlenmez ve değişiklikler kaydedilmez.
        // Bu yüzden sınav ayrı (izlenen) sorguyla yüklenir, görünürlük ayrıca kontrol edilir.
        var sinav = await db.Sinavlar.FirstOrDefaultAsync(e => e.Id == id, ct);
        var gorunurDersler = await kapsam.GorunurDerslerAsync(ct);
        if (sinav is null || !await gorunurDersler.AnyAsync(c => c.Id == sinav.DersId, ct))
            throw new BulunamadiHatasi("Sınav bulunamadı.");

        await kapsam.DonemAcikDogrulaAsync(sinav.DersId, ct);
        if (!await kapsam.YonetYetkisiAsync(sinav.DersId, ct))
            throw new YasakHatasi("Bu sınavı yalnızca derse atanmış öğretim elemanı değiştirebilir.");
        return sinav;
    }

    /// <summary>Dekanlık işlemleri (kilit açma, arşiv) için: görünür değilse 404, dönem açık değilse 409, fakültenin Dekanlığı değilse 403.</summary>
    public async Task<Sinav> DekanIcinGetirAsync(Guid id, CancellationToken ct)
    {
        // Dekanlık dersleri görmez; fakültesindeki sınava yalnız bu işlemler için ulaşır.
        var sinav = await db.Sinavlar.FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new BulunamadiHatasi("Sınav bulunamadı.");
        var fakulteId = await db.Dersler.Where(c => c.Id == sinav.DersId).Select(c => c.Bolum.FakulteId).FirstAsync(ct);
        if (!await kurum.DekaniMiAsync(fakulteId, ct)
            && !await (await kapsam.GorunurDerslerAsync(ct)).AnyAsync(c => c.Id == sinav.DersId, ct))
            throw new BulunamadiHatasi("Sınav bulunamadı.");

        await kapsam.DonemAcikDogrulaAsync(sinav.DersId, ct);
        await kurum.DekaniOldugunuDogrulaAsync(fakulteId, ct, "Sınavın kilidini açma ve arşivleme fakültenin Dekanlık Yönetimindedir.");
        return sinav;
    }
}
