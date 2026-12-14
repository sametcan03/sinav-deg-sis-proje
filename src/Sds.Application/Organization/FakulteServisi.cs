using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Abstractions;

namespace Sds.Application.Organization;

/// <summary>
/// Fakülteler. Yönergede fakülte tanımlayan bir rol yoktur: fakülteler kurulumda (kurum verisi dosyası ya da ilk
/// Dekanlık hesabı ayarı) oluşur. Dekanlık Yönetimi kendi fakültesinin adını düzenleyebilir.
/// </summary>
public class FakulteServisi(IUygulamaDbBaglami db, KurumKapsami kurum)
{
    public async Task<List<FakulteDto>> ListeleAsync(CancellationToken ct)
    {
        // Her Dekanlık yalnız kendi fakültesini görür; kurulum sorumlusu hepsini (yönettiği fakülte işaretli).
        var benim = (await kurum.BenAsync(ct)).FakulteId;
        var hepsi = kurum.TumFakultelerMi;
        return await db.Fakulteler.AsNoTracking()
            .Where(f => hepsi || f.Id == benim)
            .OrderBy(f => f.Ad)
            .Select(f => new FakulteDto(f.Id, f.Ad, f.Id == benim))
            .ToListAsync(ct);
    }

    public async Task<FakulteDto> GuncelleAsync(Guid id, FakulteIstegi istek, CancellationToken ct)
    {
        var fakulte = await db.Fakulteler.FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw new BulunamadiHatasi("Fakülte bulunamadı.");
        await kurum.DekaniOldugunuDogrulaAsync(fakulte.Id, ct, "Fakülte adını yalnızca fakültenin Dekanlık Yönetimi değiştirir.");

        var ad = istek.Ad.Trim();
        if (await db.Fakulteler.AnyAsync(f => f.Ad == ad && f.Id != id, ct))
            throw new CakismaHatasi("Bu isimde bir fakülte zaten var.");

        fakulte.Ad = ad;
        await db.SaveChangesAsync(ct);
        return new FakulteDto(fakulte.Id, fakulte.Ad, true);
    }
}
