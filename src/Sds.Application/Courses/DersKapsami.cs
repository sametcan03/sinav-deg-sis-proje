using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

/// <summary>
/// Rol bazlı ders kapsamı. Ders ve sınav servisleri "kim neyi görür / kim neyi yönetir"
/// sorusunu buradan sorar; kural tek yerde durur.
/// Görme: öğretim elemanı atandığı derslerin içeriğini görür. Bölüm Başkanlığı bölümünün derslerini tanım ve atama için
/// listeler (<see cref="TanimliDerslerAsync"/>); içeriği (sınav, not, rapor) ancak sorumlu öğretim elemanı raporları
/// Bölüm Başkanlığına gönderdiyse (<see cref="Ders.RaporDurumu"/> = Gönderildi, yönerge §11) görür. Dekanlık ders görmez; fakülteyi yalnız özet raporlardan izler.
/// Ders içeriğini (sınav, soru, not) derse atanmış öğretim elemanı (sorumlu ya da yardımcı) değiştirir;
/// dersin ayarlarını (ağırlık, öğrenme çıktıları) ve yardımcı atamalarını yalnızca sorumlu öğretim elemanı;
/// dersin tanımını ve sorumlu atamasını bölümün Bölüm Başkanlığı yönetir.
/// </summary>
public class DersKapsami(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici, KurumKapsami kurum)
{
    /// <summary>İçeriğini (sınav, sonuç, rapor, çıktı) görebileceği dersler.</summary>
    public Task<IQueryable<Ders>> GorunurDerslerAsync(CancellationToken ct) => DerslerAsync(yalnizIzinli: true, ct);

    /// <summary>Tanımını ve atamalarını görebileceği dersler: Bölüm Başkanlığı bölümün tüm derslerini görür.</summary>
    public Task<IQueryable<Ders>> TanimliDerslerAsync(CancellationToken ct) => DerslerAsync(yalnizIzinli: false, ct);

    /// <summary>Dersin içeriği görünür mü.</summary>
    public async Task<bool> IcerikGorunurMuAsync(Guid dersId, CancellationToken ct) =>
        await (await GorunurDerslerAsync(ct)).AnyAsync(c => c.Id == dersId, ct);

    private async Task<IQueryable<Ders>> DerslerAsync(bool yalnizIzinli, CancellationToken ct)
    {
        var sorgu = db.Dersler.AsNoTracking();
        if (guncelKullanici.KullaniciId is not { } kullaniciId)
            return sorgu.Where(_ => false);

        var me = await kurum.BenAsync(ct);
        var baskanMi = kurum.BolumBaskaniMi;
        var ogretimElemaniMi = kurum.OgretimElemaniMi;
        var bolumId = me.BolumId;

        return sorgu.Where(c =>
            (baskanMi && bolumId != null && c.BolumId == bolumId && (!yalnizIzinli || c.RaporDurumu == RaporDurumu.Gonderildi))
            || (ogretimElemaniMi && c.OgretimElemanlari.Any(i => i.KullaniciId == kullaniciId)));
    }

    /// <summary>Derse ait içerikleri (sınav, soru, sonuç) değiştirebilir mi: derse atanmış öğretim elemanı.</summary>
    public async Task<bool> YonetYetkisiAsync(Guid dersId, CancellationToken ct) =>
        (await YonetilebilirDersIdlerAsync([dersId], ct)).Contains(dersId);

    /// <summary>Verilen derslerden isteği yapanın yönetebildikleri. Dönemi açık olmayan ders kimse için yönetilemez.</summary>
    public async Task<HashSet<Guid>> YonetilebilirDersIdlerAsync(IReadOnlyCollection<Guid> dersIdler, CancellationToken ct)
    {
        if (!kurum.OgretimElemaniMi || guncelKullanici.KullaniciId is not { } kullaniciId)
            return [];

        var idler = await db.Dersler.AsNoTracking()
            .Where(c => dersIdler.Contains(c.Id) && c.AkademikDonem.Durum == DonemDurumu.Acik
                        && c.OgretimElemanlari.Any(ci => ci.KullaniciId == kullaniciId))
            .Select(c => c.Id)
            .ToListAsync(ct);
        return [.. idler];
    }

    /// <summary>Dersin sorumlu öğretim elemanı mı (dönem açık olmasa da; yazmadan önce <see cref="EnsureTermOpenAsync"/>).</summary>
    public async Task<bool> SorumluMiAsync(Guid dersId, CancellationToken ct) =>
        kurum.OgretimElemaniMi && guncelKullanici.KullaniciId is { } kullaniciId
        && await db.DersOgretimElemanlari.AnyAsync(
            ci => ci.DersId == dersId && ci.KullaniciId == kullaniciId && ci.Rol == DersRolu.Sorumlu, ct);

    /// <summary>
    /// Ders ayarı ve yardımcı ataması için: görünmüyorsa 404, dönem açık değilse 409, sorumlu öğretim elemanı
    /// değilse 403 (yardımcı da 403 alır).
    /// </summary>
    public async Task SorumluDogrulaAsync(Guid dersId, CancellationToken ct, string mesaj)
    {
        var gorunur = await GorunurDerslerAsync(ct);
        if (!await gorunur.AnyAsync(c => c.Id == dersId, ct))
            throw new BulunamadiHatasi("Ders bulunamadı.");
        await DonemAcikDogrulaAsync(dersId, ct);
        if (!await SorumluMiAsync(dersId, ct))
            throw new YasakHatasi(mesaj);
    }

    /// <summary>Dersin tanımını ve öğretim elemanı atamalarını değiştirebilir mi: dersin bölümünün Bölüm Başkanlığı.</summary>
    public async Task<bool> IdareYetkisiAsync(Guid dersId, CancellationToken ct)
    {
        var bolumId = await db.Dersler.AsNoTracking().Where(c => c.Id == dersId)
            .Select(c => (Guid?)c.BolumId).FirstOrDefaultAsync(ct);
        return bolumId is { } d && await kurum.BaskaniMiAsync(d, ct);
    }

    /// <summary>
    /// Kapalı ya da arşivdeki dönemin dersinde hiçbir veri değiştirilemez (409). Yazan her servis, yetki
    /// kontrolünden önce bunu çağırır; böylece kullanıcı "yetkiniz yok" yerine asıl nedeni görür.
    /// </summary>
    public async Task DonemAcikDogrulaAsync(Guid dersId, CancellationToken ct)
    {
        var donem = await db.Dersler.AsNoTracking().IgnoreQueryFilters()
            .Where(c => c.Id == dersId)
            .Select(c => new { c.AkademikDonem.Yil, c.AkademikDonem.Sezon, c.AkademikDonem.Durum })
            .FirstOrDefaultAsync(ct);
        if (donem is null || donem.Durum == DonemDurumu.Acik)
            return;
        throw new CakismaHatasi(donem.Durum == DonemDurumu.Arsivlenen
            ? $"{donem.Yil} {SezonAdi(donem.Sezon)} dönemi arşivlendi; bu dersin verileri değiştirilemez."
            : $"{donem.Yil} {SezonAdi(donem.Sezon)} dönemi kapalı; değişiklik için Dekanlığın dönemi yeniden açması gerekir.");
    }

    public static string SezonAdi(Donem sezon) => sezon switch
    {
        Donem.Guz => "Güz",
        Donem.Bahar => "Bahar",
        Donem.Yaz => "Yaz",
        _ => sezon.ToString()
    };
}
