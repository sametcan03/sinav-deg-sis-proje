using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Application.Common;

/// <summary>
/// Kurum kapsamı: isteği yapanın bölümü ve fakültesi. Yönergedeki rollerin yetki sınırı buradan okunur:
/// Dekanlık Yönetimi kendi fakültesinde, Bölüm Başkanlığı kendi bölümünde yetkilidir. İstek başına bir kez yüklenir.
/// </summary>
public class KurumKapsami(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici)
{
    public record Ben(Guid? BolumId, Guid? FakulteId);

    private Ben? _ben;

    public KullaniciRolleri Roller => guncelKullanici.Roller;
    public Guid? KullaniciId => guncelKullanici.KullaniciId;
    public bool DekanMi => guncelKullanici.Roller.HasFlag(KullaniciRolleri.Dekan);
    public bool BolumBaskaniMi => guncelKullanici.Roller.HasFlag(KullaniciRolleri.BolumBaskani);
    public bool OgretimElemaniMi => guncelKullanici.Roller.HasFlag(KullaniciRolleri.OgretimElemani);
    /// <summary>Kurulum sorumlusu: Dekanlık yetkisi tüm fakültelerde geçerlidir (seçtiği fakülte üzerinden).</summary>
    public bool TumFakultelerMi => DekanMi && guncelKullanici.TumFakultelerMi;

    public async Task<Ben> BenAsync(CancellationToken ct)
    {
        if (_ben is not null)
            return _ben;
        if (guncelKullanici.KullaniciId is not { } kullaniciId)
            return _ben = new Ben(null, null);

        _ben = await db.Kullanicilar.AsNoTracking()
                  .Where(u => u.Id == kullaniciId)
                  .Select(u => new Ben(u.BolumId, u.Bolum != null ? u.Bolum.FakulteId : null))
                  .FirstOrDefaultAsync(ct)
              ?? new Ben(null, null);
        // Kurulum sorumlusu seçtiği fakültenin Dekanlığı gibi çalışır; bölümü (Bölüm Başkanlığı kapsamı) değişmez.
        if (TumFakultelerMi && guncelKullanici.SeciliFakulteId is { } secili && secili != _ben.FakulteId
            && await db.Fakulteler.AnyAsync(f => f.Id == secili, ct))
            _ben = _ben with { FakulteId = secili };
        return _ben;
    }

    /// <summary>Dekanlık Yönetimi kendi fakültesinde.</summary>
    public async Task<bool> DekaniMiAsync(Guid fakulteId, CancellationToken ct) =>
        DekanMi && (await BenAsync(ct)).FakulteId == fakulteId;

    /// <summary>Bölüm Başkanlığı kendi bölümünde.</summary>
    public async Task<bool> BaskaniMiAsync(Guid bolumId, CancellationToken ct) =>
        BolumBaskaniMi && (await BenAsync(ct)).BolumId == bolumId;

    /// <summary>Dekanlık rolü yoksa ya da fakülte başkasınınsa 403.</summary>
    public async Task DekaniOldugunuDogrulaAsync(Guid fakulteId, CancellationToken ct, string? mesaj = null)
    {
        if (!await DekaniMiAsync(fakulteId, ct))
            throw new YasakHatasi(mesaj ?? "Bu işlem yalnızca fakültenin Dekanlık Yönetimine açıktır.");
    }

    /// <summary>Bölüm Başkanlığı rolü yoksa ya da bölüm başkasınınsa 403.</summary>
    public async Task BaskaniOldugunuDogrulaAsync(Guid bolumId, CancellationToken ct, string? mesaj = null)
    {
        if (!await BaskaniMiAsync(bolumId, ct))
            throw new YasakHatasi(mesaj ?? "Bu işlem yalnızca bölümün Bölüm Başkanlığına açıktır.");
    }

    /// <summary>Dekanlık rolü varsa fakültesini döner, yoksa 403. Fakültesiz Dekanlık hesabı da 403 alır.</summary>
    public async Task<Guid> DekanFakultesiGerektirAsync(CancellationToken ct)
    {
        if (!DekanMi || (await BenAsync(ct)).FakulteId is not { } fakulteId)
            throw new YasakHatasi("Bu işlem yalnızca Dekanlık Yönetimine açıktır.");
        return fakulteId;
    }

    public async Task<Guid> BolumunFakultesiAsync(Guid bolumId, CancellationToken ct) =>
        await db.Bolumler.Where(d => d.Id == bolumId).Select(d => (Guid?)d.FakulteId).FirstOrDefaultAsync(ct)
        ?? throw new HataliIstekHatasi("Bölüm bulunamadı.", "DepartmentId");
}
