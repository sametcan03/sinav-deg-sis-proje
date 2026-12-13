using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Terms;

/// <summary>
/// Akademik dönemler fakülteye bağlıdır. Fakültenin Dekanlık Yönetimi dönem açar, kapatır, yeniden açar ve arşivler;
/// fakültedeki herkes dönemleri görür.
/// Durum akışı: Açık ⇄ Kapalı → Arşiv. Arşiv geri alınmaz. Kapalı ve arşivdeki dönemin dersleri ve sınavları
/// değiştirilemez (bkz. <see cref="Courses.CourseScope.EnsureTermOpenAsync"/>).
/// </summary>
public class AkademikDonemServisi(IUygulamaDbBaglami db, KurumKapsami kurum, Grading.NotKurallariServisi kurallar)
{
    /// <summary>İsteği yapanın fakültesinin dönemleri.</summary>
    public async Task<List<AkademikDonemDto>> ListeleAsync(CancellationToken ct)
    {
        var fakulteId = (await kurum.BenAsync(ct)).FakulteId;
        return (await db.AkademikDonemler.AsNoTracking()
            .Where(t => t.FakulteId == fakulteId)
            .Select(t => new
            {
                t.Id, t.Yil, t.Sezon, t.Durum, DersSayisi = t.Dersler.Count(c => !c.SilindiMi),
                t.OlusturmaZamani, t.KapanisZamani, t.ArsivlenmeZamani
            })
            .ToListAsync(ct))
        .OrderByDescending(t => t.Yil).ThenByDescending(t => t.Sezon)
        .Select(t => new AkademikDonemDto(t.Id, t.Yil, t.Sezon.ToString(), t.Durum.ToString(), t.DersSayisi,
            t.OlusturmaZamani, t.KapanisZamani, t.ArsivlenmeZamani))
        .ToList();
    }

    public async Task<AkademikDonemDto> GetirAsync(Guid id, CancellationToken ct) =>
        (await ListeleAsync(ct)).FirstOrDefault(t => t.Id == id) ?? throw new BulunamadiHatasi("Dönem bulunamadı.");

    public async Task<AkademikDonemDto> OlusturAsync(AkademikDonemIstegi istek, CancellationToken ct)
    {
        var fakulteId = await kurum.DekanFakultesiGerektirAsync(ct);

        var yil = istek.Yil.Trim();
        if (!GecerliYilMi(yil))
            throw new HataliIstekHatasi("Akademik yıl art arda iki yıl olmalı (ör. 2026-2027).", nameof(istek.Yil));
        if (!Enum.IsDefined(istek.Sezon))
            throw new HataliIstekHatasi("Dönem Güz, Bahar ya da Yaz olmalı.", nameof(istek.Sezon));
        if (await db.AkademikDonemler.AnyAsync(t => t.FakulteId == fakulteId && t.Yil == yil && t.Sezon == istek.Sezon, ct))
            throw new CakismaHatasi("Bu akademik yıl ve dönem fakültede zaten açılmış.");

        // Yeni dönem fakültenin en son not kuralları sürümüyle açılır.
        var enSonKurallar = await kurallar.FakulteninEnSonuAsync(fakulteId, ct);
        var donem = new AkademikDonem { FakulteId = fakulteId, Yil = yil, Sezon = istek.Sezon, NotlandirmaKuralSetId = enSonKurallar.Id };
        db.AkademikDonemler.Add(donem);
        await db.SaveChangesAsync(ct);
        return await GetirAsync(donem.Id, ct);
    }

    public Task<AkademikDonemDto> KapatAsync(Guid id, CancellationToken ct) =>
        GecisAsync(id, DonemDurumu.Acik, DonemDurumu.Kapali, "Yalnızca açık dönem kapatılabilir.", ct);

    public Task<AkademikDonemDto> YenidenAcAsync(Guid id, CancellationToken ct) =>
        GecisAsync(id, DonemDurumu.Kapali, DonemDurumu.Acik, "Yalnızca kapalı dönem yeniden açılabilir; arşiv geri alınamaz.", ct);

    public Task<AkademikDonemDto> ArsivAsync(Guid id, CancellationToken ct) =>
        GecisAsync(id, DonemDurumu.Kapali, DonemDurumu.Arsivlenen, "Önce dönem kapatılmalı; yalnızca kapalı dönem arşivlenebilir.", ct);

    /// <summary>Yalnızca hiç dersi olmayan (yanlış açılmış) dönem silinir.</summary>
    public async Task SilAsync(Guid id, CancellationToken ct)
    {
        var donem = await YonetilebilirYukleAsync(id, ct);
        if (await db.Dersler.IgnoreQueryFilters().AnyAsync(c => c.AkademikDonemId == id, ct))
            throw new CakismaHatasi("Dersi olan dönem silinemez; kapatılıp arşivlenebilir.");

        db.AkademikDonemler.Remove(donem);
        await db.SaveChangesAsync(ct);
    }

    private async Task<AkademikDonemDto> GecisAsync(
        Guid id, DonemDurumu kimden, DonemDurumu kime, string hata, CancellationToken ct)
    {
        var donem = await YonetilebilirYukleAsync(id, ct);
        if (donem.Durum != kimden)
            throw new CakismaHatasi(hata);

        donem.Durum = kime;
        switch (kime)
        {
            case DonemDurumu.Kapali: donem.KapanisZamani = DateTime.UtcNow; break;
            case DonemDurumu.Acik: donem.KapanisZamani = null; break;
            case DonemDurumu.Arsivlenen: donem.ArsivlenmeZamani = DateTime.UtcNow; break;
        }
        await db.SaveChangesAsync(ct);
        return await GetirAsync(id, ct);
    }

    /// <summary>Başka fakültenin dönemi 404; Dekanlık değilse 403.</summary>
    private async Task<AkademikDonem> YonetilebilirYukleAsync(Guid id, CancellationToken ct)
    {
        var donem = await db.AkademikDonemler.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (donem is null || donem.FakulteId != (await kurum.BenAsync(ct)).FakulteId)
            throw new BulunamadiHatasi("Dönem bulunamadı.");
        await kurum.DekaniOldugunuDogrulaAsync(donem.FakulteId, ct, "Dönemleri yalnızca fakültenin Dekanlık Yönetimi yönetir.");
        return donem;
    }

    /// <summary>"2026-2027": ikinci yıl birinciden bir fazla.</summary>
    public static bool GecerliYilMi(string yil) =>
        yil.Length == 9 && yil[4] == '-'
        && int.TryParse(yil[..4], out var ilk) && int.TryParse(yil[5..], out var ikinci)
        && ilk >= 2000 && ikinci == ilk + 1;
}
