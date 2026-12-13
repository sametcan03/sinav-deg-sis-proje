using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;

namespace Sds.Application.Organization;

/// <summary>Bölümler. Listeyi herkes görür; tanımlama, düzenleme ve silme fakültenin Dekanlık Yönetimindedir.</summary>
public class BolumServisi(IUygulamaDbBaglami db, KurumKapsami kurum)
{
    public async Task<List<BolumDto>> ListeleAsync(Guid? fakulteId, CancellationToken ct) =>
        await db.Bolumler.AsNoTracking()
            .Where(d => fakulteId == null || d.FakulteId == fakulteId)
            .OrderBy(d => d.Fakulte.Ad).ThenBy(d => d.Ad)
            .Select(d => new BolumDto(d.Id, d.FakulteId, d.Fakulte.Ad, d.Ad))
            .ToListAsync(ct);

    public async Task<BolumDto> OlusturAsync(BolumIstegi istek, CancellationToken ct)
    {
        var fakulte = await db.Fakulteler.FirstOrDefaultAsync(f => f.Id == istek.FakulteId, ct)
            ?? throw new HataliIstekHatasi("Fakülte bulunamadı.");
        await kurum.DekaniOldugunuDogrulaAsync(fakulte.Id, ct, "Bölümü yalnızca fakültenin Dekanlık Yönetimi tanımlar.");

        var ad = istek.Ad.Trim();
        if (await db.Bolumler.AnyAsync(d => d.FakulteId == fakulte.Id && d.Ad == ad, ct))
            throw new CakismaHatasi("Bu fakültede aynı isimde bir bölüm zaten var.");

        var bolum = new Bolum { FakulteId = fakulte.Id, Ad = ad };
        db.Bolumler.Add(bolum);
        await db.SaveChangesAsync(ct);
        return new BolumDto(bolum.Id, fakulte.Id, fakulte.Ad, bolum.Ad);
    }

    public async Task<BolumDto> GuncelleAsync(Guid id, BolumIstegi istek, CancellationToken ct)
    {
        var bolum = await db.Bolumler.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new BulunamadiHatasi("Bölüm bulunamadı.");
        await kurum.DekaniOldugunuDogrulaAsync(bolum.FakulteId, ct, "Bölümü yalnızca fakültenin Dekanlık Yönetimi düzenler.");
        if (istek.FakulteId != bolum.FakulteId)
            throw new HataliIstekHatasi("Bölüm başka fakülteye taşınamaz.", nameof(BolumIstegi.FakulteId));
        var fakulte = await db.Fakulteler.FirstAsync(f => f.Id == bolum.FakulteId, ct);

        var ad = istek.Ad.Trim();
        if (await db.Bolumler.AnyAsync(d => d.FakulteId == fakulte.Id && d.Ad == ad && d.Id != id, ct))
            throw new CakismaHatasi("Bu fakültede aynı isimde bir bölüm zaten var.");

        bolum.FakulteId = fakulte.Id;
        bolum.Ad = ad;
        await db.SaveChangesAsync(ct);
        return new BolumDto(bolum.Id, fakulte.Id, fakulte.Ad, bolum.Ad);
    }

    public async Task SilAsync(Guid id, CancellationToken ct)
    {
        var bolum = await db.Bolumler.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new BulunamadiHatasi("Bölüm bulunamadı.");
        await kurum.DekaniOldugunuDogrulaAsync(bolum.FakulteId, ct, "Bölümü yalnızca fakültenin Dekanlık Yönetimi siler.");

        var kullanimda = await db.Kullanicilar.AnyAsync(u => u.BolumId == id, ct)
            || await db.Dersler.IgnoreQueryFilters().AnyAsync(c => c.BolumId == id, ct);
        if (kullanimda)
            throw new CakismaHatasi("Bölümde kullanıcı ya da ders var, silinemez.");

        db.Bolumler.Remove(bolum);
        await db.SaveChangesAsync(ct);
    }
}
