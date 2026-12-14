using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Audit;

/// <summary>
/// Denetim kayıtlarını yalnızca okur; yazma/değiştirme/silme yolu bilerek yoktur. Yetki hiyerarşisi (yönerge §8):
/// Dekanlık fakültesindeki kullanıcıların ve fakültenin derslerinin kayıtlarını (ve kullanıcısız sistem kayıtlarını),
/// Bölüm Başkanlığı bölümündeki kullanıcıların ve bölümün derslerinin kayıtlarını, öğretim elemanı kendi kayıtlarını ve
/// sorumlusu olduğu derslere atadığı yardımcıların kayıtlarını görür. Çok rollü kullanıcı kapsamların birleşimini görür.
/// </summary>
public class DenetimGunlukServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici)
{
    /// <summary>Bir indirmede en fazla satır.</summary>
    public const int EnFazlaIndirme = 50_000;

    public async Task<SayfaliSonuc<DenetimGunlukDto>> ListeleAsync(DenetimGunlukSorgusu filtre, CancellationToken ct)
    {
        var sayfa = Math.Clamp(filtre.Sayfa, 1, 1_000_000);
        var boyut = Math.Clamp(filtre.SayfaBoyutu, 1, 100);

        var sorgu = Suz(await KapsamAsync(ct), filtre);

        var toplam = await sorgu.LongCountAsync(ct);
        var satirlar = await sorgu
            .OrderByDescending(a => a.GerceklesmeZamani).ThenByDescending(a => a.Id)
            .Skip((sayfa - 1) * boyut).Take(boyut)
            .ToListAsync(ct);

        return new SayfaliSonuc<DenetimGunlukDto>(satirlar.Select(Harita).ToList(), sayfa, boyut, toplam);
    }

    /// <summary>Filtreye uyan kayıtların CSV dökümü (Excel açar; UTF-8 BOM, noktalı virgül). Sayfalama yok, üst sınır var.</summary>
    public async Task<byte[]> CsvAsync(DenetimGunlukSorgusu filtre, CancellationToken ct)
    {
        var satirlar = await Suz(await KapsamAsync(ct), filtre)
            .OrderByDescending(a => a.GerceklesmeZamani).ThenByDescending(a => a.Id)
            .Take(EnFazlaIndirme)
            .ToListAsync(ct);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Kayıt no;Zaman (UTC);Kullanıcı;İşlem;Kayıt türü;Kayıt no (varlık);Özet;IP;Önceki değerler;Yeni değerler");
        foreach (var a in satirlar)
            sb.AppendLine(string.Join(';', new[]
            {
                a.Id.ToString(), a.GerceklesmeZamani.ToString("yyyy-MM-dd HH:mm:ss"), a.KullaniciEpostasi, a.Islem, a.VarlikTuru,
                a.VarlikId, a.Ozet, a.IpAdresi, a.EskiDegerler, a.YeniDegerler
            }.Select(Hucre)));
        return [.. System.Text.Encoding.UTF8.GetPreamble(), .. System.Text.Encoding.UTF8.GetBytes(sb.ToString())];
    }

    // CSV hücresi: tırnak/ayraç/satır sonu kaçışı; formül enjeksiyonuna karşı = + - @ ile başlayan metin tırnakla başlatılır.
    private static string Hucre(string? v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        if (v[0] is '=' or '+' or '-' or '@' or '\t' or '\r') v = "'" + v;
        return v.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    /// <summary>İsteği yapanın görebildiği kayıtlar (§8 hiyerarşisi).</summary>
    private async Task<IQueryable<DenetimGunlugu>> KapsamAsync(CancellationToken ct)
    {
        if (guncelKullanici.KullaniciId is not { } benId)
            throw new YetkisizHatasi();
        var roller = guncelKullanici.Roller;
        if ((roller & (KullaniciRolleri.Dekan | KullaniciRolleri.BolumBaskani | KullaniciRolleri.OgretimElemani)) == 0)
            throw new YasakHatasi();

        var ben = await db.Kullanicilar.AsNoTracking().Where(u => u.Id == benId)
            .Select(u => new { u.BolumId, FakulteId = (Guid?)u.Bolum!.FakulteId }).FirstAsync(ct);
        var dersTurleri = DenetimVarlikAdlari.Esdegerler("Ders");
        var sinavTurleri = DenetimVarlikAdlari.Esdegerler("Sinav");

        var dekan = roller.HasFlag(KullaniciRolleri.Dekan) && ben.FakulteId != null;
        var baskan = roller.HasFlag(KullaniciRolleri.BolumBaskani) && ben.BolumId != null;
        var hoca = roller.HasFlag(KullaniciRolleri.OgretimElemani);

        // Kapsamdaki kullanıcılar ve dersler (kimlik metinleriyle; varlık kimliği metin olarak tutulur).
        var kullanicilar = db.Kullanicilar.Where(u =>
            (dekan && u.Bolum != null && u.Bolum.FakulteId == ben.FakulteId)
            || (baskan && u.BolumId == ben.BolumId)
            || (hoca && (u.Id == benId || db.DersOgretimElemanlari.Any(y => y.KullaniciId == u.Id && y.Rol == DersRolu.Yardimci
                    && db.DersOgretimElemanlari.Any(s => s.DersId == y.DersId && s.KullaniciId == benId && s.Rol == DersRolu.Sorumlu)))))
            .Select(u => (Guid?)u.Id);
        var dersler = db.Dersler.IgnoreQueryFilters().Where(c =>
            (dekan && c.Bolum.FakulteId == ben.FakulteId) || (baskan && c.BolumId == ben.BolumId));
        var dersIdleri = dersler.Select(c => c.Id.ToString());
        var sinavIdleri = db.Sinavlar.IgnoreQueryFilters().Where(e => dersler.Any(c => c.Id == e.DersId)).Select(e => e.Id.ToString());

        return db.DenetimKayitlari.AsNoTracking().Where(a =>
            kullanicilar.Contains(a.KullaniciId)
            || (dekan && a.KullaniciId == null)
            || (dersTurleri.Contains(a.VarlikTuru) && dersIdleri.Contains(a.VarlikId!))
            || (sinavTurleri.Contains(a.VarlikTuru) && sinavIdleri.Contains(a.VarlikId!)));
    }

    private static IQueryable<DenetimGunlugu> Suz(IQueryable<DenetimGunlugu> sorgu, DenetimGunlukSorgusu filtre)
    {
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
        return sorgu;
    }

    public async Task<DenetimGunlukDto> GetirAsync(long id, CancellationToken ct)
    {
        var satir = await (await KapsamAsync(ct)).FirstOrDefaultAsync(a => a.Id == id, ct)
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
