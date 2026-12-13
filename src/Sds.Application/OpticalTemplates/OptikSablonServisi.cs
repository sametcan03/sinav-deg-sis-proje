using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.OpticalTemplates;

/// <summary>
/// Optik okuyucu şablonları. Yönetim Dekanlık Yönetimindedir (yönerge §2); diğer kullanıcılar
/// sınavda seçebilmek için yalnızca aktif şablonları görür.
/// </summary>
public class OptikSablonServisi(IUygulamaDbBaglami db, IGuncelKullanici guncelKullanici)
{
    private static readonly string[] DesteklenenKodlamalar = ["UTF-8", "windows-1254", "ISO-8859-9"];

    // ---------- Okuma ----------

    public async Task<List<OptikSablonDto>> ListeleAsync(CancellationToken ct) =>
        await DtolaraDonustur(GorunurSablonlar().OrderBy(t => t.Ad)).ToListAsync(ct);

    public async Task<OptikSablonDto> GetirAsync(Guid id, CancellationToken ct) =>
        await DtolaraDonustur(GorunurSablonlar().Where(t => t.Id == id)).FirstOrDefaultAsync(ct)
            ?? throw new BulunamadiHatasi("Optik şablon bulunamadı.");

    /// <summary>Örnek satırların bu şablonla nasıl okunacağını gösterir; hiçbir şey kaydetmez.</summary>
    public async Task<List<OptikOnizlemeSatirDto>> OnizlemeAsync(Guid id, OptikOnizlemeIstegi istek, CancellationToken ct)
    {
        var sablon = await GorunurSablonlar().FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new BulunamadiHatasi("Optik şablon bulunamadı.");

        return istek.Dizeler.Select((dize, i) =>
        {
            var p = OptikDizeAyristiricisi.Ayristir(sablon, dize ?? string.Empty, istek.SoruSayisi);
            return new OptikOnizlemeSatirDto(i + 1, p.OgrenciNo, p.TamAd, p.Kitapcik, p.SinavTuru,
                p.Cevaplar, p.BosSayi, p.CokluSayi, p.GecersizSayi, p.Uyarilar);
        }).ToList();
    }

    // ---------- Yönetim (Dekanlık Yönetimi) ----------

    public async Task<OptikSablonDto> OlusturAsync(OptikSablonIstegi istek, CancellationToken ct)
    {
        guncelKullanici.RollerdenBiriOlmali(KullaniciRolleri.Dekan);
        var ad = istek.Ad.Trim();
        await BenzersizAdDogrulaAsync(ad, null, ct);
        Dogrula(istek);

        var sablon = new OptikSablon();
        Uygula(sablon, istek, ad);
        db.OptikSablonlar.Add(sablon);
        await AnlikAsync(sablon, ct);
        await db.SaveChangesAsync(ct);
        return await GetirAsync(sablon.Id, ct);
    }

    public async Task<OptikSablonDto> GuncelleAsync(Guid id, OptikSablonIstegi istek, CancellationToken ct)
    {
        guncelKullanici.RollerdenBiriOlmali(KullaniciRolleri.Dekan);
        var sablon = await db.OptikSablonlar.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new BulunamadiHatasi("Optik şablon bulunamadı.");

        var ad = istek.Ad.Trim();
        await BenzersizAdDogrulaAsync(ad, id, ct);
        Dogrula(istek);

        // Taslak dışındaki bir sınavda kullanılan şablonun alan düzeni değişirse, o sınavın
        // optik verisi farklı okunur. Bu durumda yalnızca ad ve aktiflik değiştirilebilir.
        if (DuzenDegisen(sablon, istek)
            && await db.Sinavlar.IgnoreQueryFilters()
                .AnyAsync(e => e.OptikSablonId == id && e.Durum != SinavDurumu.Taslak, ct))
            throw new CakismaHatasi(
                "Şablon taslak dışındaki sınavlarda kullanılıyor; alan düzeni değiştirilemez. Yeni bir şablon oluşturun.");

        Uygula(sablon, istek, ad);
        await AnlikAsync(sablon, ct);
        await db.SaveChangesAsync(ct);
        return await GetirAsync(id, ct);
    }

    /// <summary>Hiçbir sınavda (silinmişler dahil) kullanılmayan şablon silinir; kullanılıyorsa pasife alınmalı.</summary>
    public async Task SilAsync(Guid id, CancellationToken ct)
    {
        guncelKullanici.RollerdenBiriOlmali(KullaniciRolleri.Dekan);
        var sablon = await db.OptikSablonlar.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new BulunamadiHatasi("Optik şablon bulunamadı.");

        if (await db.Sinavlar.IgnoreQueryFilters().AnyAsync(e => e.OptikSablonId == id, ct))
            throw new CakismaHatasi("Şablon sınavlarda kullanılıyor, silinemez. Pasife alabilirsiniz.");

        db.OptikSablonlar.Remove(sablon);
        await db.SaveChangesAsync(ct);
    }

    // ---------- Yardımcılar ----------

    /// <summary>Şablonun bütün sürümleri (yeniden eskiye).</summary>
    public async Task<List<SurumDto>> SurumlerAsync(Guid id, CancellationToken ct)
    {
        await GetirAsync(id, ct);
        return await Surumleme.ListeleAsync(db, Surumleme.OptikSablon, id, ct);
    }

    // 3.5: alan düzeni ve ayarların her değişikliği bir sürüm.
    private Task AnlikAsync(OptikSablon t, CancellationToken ct) =>
        Surumleme.EkleAsync(db, Surumleme.OptikSablon, t.Id, "", AnlikIcerigi(t), guncelKullanici.KullaniciId ?? throw new YetkisizHatasi(), ct);

    /// <summary>Sürüm içeriği (geçiş migration'ı aynı alanları yazar).</summary>
    public static object AnlikIcerigi(OptikSablon t) => new
    {
        t.Ad, t.AktifMi, t.OgrenciNoBaslatma, t.OgrenciNoBitis, t.TamAdBaslatmasi, t.TamAdBitisi, t.KitapcikBaslatmasi, t.KitapcikBitisi,
        t.SinavTurBaslatmasi, t.SinavTurBitisi, t.CevaplarBaslatmasi, t.SecenekSayisi, t.BosIsaret, t.CokluIsaret, t.Kodlama
    };

    private IQueryable<OptikSablon> GorunurSablonlar()
    {
        var sorgu = db.OptikSablonlar.AsNoTracking();
        return guncelKullanici.Roller.HasFlag(KullaniciRolleri.Dekan) ? sorgu : sorgu.Where(t => t.AktifMi);
    }

    private IQueryable<OptikSablonDto> DtolaraDonustur(IQueryable<OptikSablon> sorgu) =>
        sorgu.Select(t => new OptikSablonDto(
            t.Id, t.Ad,
            t.OgrenciNoBaslatma, t.OgrenciNoBitis,
            t.TamAdBaslatmasi, t.TamAdBitisi,
            t.KitapcikBaslatmasi, t.KitapcikBitisi,
            t.SinavTurBaslatmasi, t.SinavTurBitisi,
            t.CevaplarBaslatmasi, t.SecenekSayisi,
            t.BosIsaret, t.CokluIsaret, t.Kodlama,
            t.AktifMi,
            db.Sinavlar.Count(e => e.OptikSablonId == t.Id)));

    private async Task BenzersizAdDogrulaAsync(string ad, Guid? harictutmaId, CancellationToken ct)
    {
        var alt = ad.ToLower();
        if (await db.OptikSablonlar.AnyAsync(t => t.Ad.ToLower() == alt && t.Id != harictutmaId, ct))
            throw new CakismaHatasi("Bu isimde bir optik şablon zaten var.");
    }

    private static void Dogrula(OptikSablonIstegi r)
    {
        if ((r.SinavTurBaslatmasi is null) != (r.SinavTurBitisi is null))
            throw new HataliIstekHatasi("Sınav türü alanı için başlangıç ve bitiş birlikte girilmeli.");

        var alanlar = new List<(string Ad, int Baslatma, int Bitis)>
        {
            ("Öğrenci no", r.OgrenciNoBaslatma, r.OgrenciNoBitis),
            ("Ad soyad", r.TamAdBaslatmasi, r.TamAdBitisi),
            ("Kitapçık", r.KitapcikBaslatmasi, r.KitapcikBitisi)
        };
        if (r.SinavTurBaslatmasi is { } ets && r.SinavTurBitisi is { } ete)
            alanlar.Add(("Sınav türü", ets, ete));

        foreach (var f in alanlar)
        {
            if (f.Bitis < f.Baslatma)
                throw new HataliIstekHatasi($"{f.Ad}: bitiş konumu başlangıçtan küçük olamaz.");
            if (f.Bitis >= r.CevaplarBaslatmasi)
                throw new HataliIstekHatasi($"{f.Ad} alanı cevap alanından ({r.CevaplarBaslatmasi}) önce bitmeli.");
        }

        var sirali = alanlar.OrderBy(f => f.Baslatma).ToList();
        for (var i = 1; i < sirali.Count; i++)
            if (sirali[i].Baslatma <= sirali[i - 1].Bitis)
                throw new HataliIstekHatasi($"{sirali[i - 1].Ad} ve {sirali[i].Ad} alanları çakışıyor.");

        if (r.BosIsaret == r.CokluIsaret)
            throw new HataliIstekHatasi("Boş ve çoklu işaret karakterleri farklı olmalı.");
        foreach (var isaret in new[] { r.BosIsaret, r.CokluIsaret })
        {
            var c = char.ToUpperInvariant(isaret[0]);
            if (c >= 'A' && c < 'A' + r.SecenekSayisi)
                throw new HataliIstekHatasi($"'{isaret}' bir seçenek harfi; işaret olarak kullanılamaz.");
        }

        if (!string.IsNullOrWhiteSpace(r.Kodlama) && StandartKodlama(r.Kodlama) is null)
            throw new HataliIstekHatasi($"Desteklenen karakter kodlamaları: {string.Join(", ", DesteklenenKodlamalar)}.");
    }

    private static string? StandartKodlama(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : DesteklenenKodlamalar.FirstOrDefault(e => e.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));

    private static bool DuzenDegisen(OptikSablon t, OptikSablonIstegi r) =>
        t.OgrenciNoBaslatma != r.OgrenciNoBaslatma || t.OgrenciNoBitis != r.OgrenciNoBitis
        || t.TamAdBaslatmasi != r.TamAdBaslatmasi || t.TamAdBitisi != r.TamAdBitisi
        || t.KitapcikBaslatmasi != r.KitapcikBaslatmasi || t.KitapcikBitisi != r.KitapcikBitisi
        || t.SinavTurBaslatmasi != r.SinavTurBaslatmasi || t.SinavTurBitisi != r.SinavTurBitisi
        || t.CevaplarBaslatmasi != r.CevaplarBaslatmasi || t.SecenekSayisi != r.SecenekSayisi
        || t.BosIsaret != r.BosIsaret || t.CokluIsaret != r.CokluIsaret
        || t.Kodlama != StandartKodlama(r.Kodlama);

    private static void Uygula(OptikSablon t, OptikSablonIstegi r, string ad)
    {
        t.Ad = ad;
        t.OgrenciNoBaslatma = r.OgrenciNoBaslatma;
        t.OgrenciNoBitis = r.OgrenciNoBitis;
        t.TamAdBaslatmasi = r.TamAdBaslatmasi;
        t.TamAdBitisi = r.TamAdBitisi;
        t.KitapcikBaslatmasi = r.KitapcikBaslatmasi;
        t.KitapcikBitisi = r.KitapcikBitisi;
        t.SinavTurBaslatmasi = r.SinavTurBaslatmasi;
        t.SinavTurBitisi = r.SinavTurBitisi;
        t.CevaplarBaslatmasi = r.CevaplarBaslatmasi;
        t.SecenekSayisi = r.SecenekSayisi;
        t.BosIsaret = r.BosIsaret;
        t.CokluIsaret = r.CokluIsaret;
        t.Kodlama = StandartKodlama(r.Kodlama);
        t.AktifMi = r.AktifMi;
    }
}
