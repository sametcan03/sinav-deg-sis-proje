using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Audit;

/// <summary>Denetim kayıtlarını yalnızca okur. Yazma/değiştirme/silme yolu bilerek yoktur.</summary>
public class DenetimGunlukServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici)
{
    public async Task<SayfaliSonuc<DenetimGunlukDto>> ListeleAsync(DenetimGunlukSorgusu filtre, CancellationToken ct)
    {
        guncelKullanici.RollerdenBiriOlmali(KullaniciRolleri.Dekan);

        var sayfa = Math.Clamp(filtre.Sayfa, 1, 1_000_000);
        var boyut = Math.Clamp(filtre.SayfaBoyutu, 1, 100);

        var sorgu = db.DenetimKayitlari.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filtre.KullaniciEpostasi))
        {
            var eposta = filtre.KullaniciEpostasi.Trim().ToLower();
            sorgu = sorgu.Where(a => a.KullaniciEpostasi.ToLower().Contains(eposta));
        }
        if (!string.IsNullOrWhiteSpace(filtre.Islem))
        {
            var islem = filtre.Islem.Trim();
            sorgu = sorgu.Where(a => a.Islem == islem);
        }
        if (!string.IsNullOrWhiteSpace(filtre.VarlikTuru))
        {
            var turler = DenetimVarlikAdlari.Esdegerler(filtre.VarlikTuru.Trim());
            sorgu = sorgu.Where(a => turler.Contains(a.VarlikTuru));
        }
        if (!string.IsNullOrWhiteSpace(filtre.VarlikId))
        {
            var varlikId = filtre.VarlikId.Trim();
            sorgu = sorgu.Where(a => a.VarlikId == varlikId);
        }
        if (filtre.Kimden is { } kimden)
        {
            var utcden = UtcyeDonustur(kimden);
            sorgu = sorgu.Where(a => a.GerceklesmeZamani >= utcden);
        }
        if (filtre.Kime is { } kime)
        {
            var utcye = UtcyeDonustur(kime);
            sorgu = sorgu.Where(a => a.GerceklesmeZamani <= utcye);
        }

        var toplam = await sorgu.LongCountAsync(ct);
        var satirlar = await sorgu
            .OrderByDescending(a => a.GerceklesmeZamani).ThenByDescending(a => a.Id)
            .Skip((sayfa - 1) * boyut).Take(boyut)
            .ToListAsync(ct);

        return new SayfaliSonuc<DenetimGunlukDto>(satirlar.Select(Harita).ToList(), sayfa, boyut, toplam);
    }

    public async Task<DenetimGunlukDto> GetirAsync(long id, CancellationToken ct)
    {
        guncelKullanici.RollerdenBiriOlmali(KullaniciRolleri.Dekan);

        var satir = await db.DenetimKayitlari.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new BulunamadiHatasi("Kayıt bulunamadı.");
        return Harita(satir);
    }

    // Npgsql, "timestamptz" sütunlarına yalnızca UTC DateTime yazar/karşılaştırır.
    private static DateTime UtcyeDonustur(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static DenetimGunlukDto Harita(DenetimGunlugu a) =>
        new(a.Id, a.GerceklesmeZamani, a.KullaniciId, a.KullaniciEpostasi, a.Islem, a.VarlikTuru, a.VarlikId,
            a.Ozet, a.IpAdresi, JsonAyristir(a.EskiDegerler), JsonAyristir(a.YeniDegerler));

    private static JsonElement? JsonAyristir(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<JsonElement>(json);
}
