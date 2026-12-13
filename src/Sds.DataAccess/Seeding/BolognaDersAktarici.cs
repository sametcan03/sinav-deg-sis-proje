using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.DataAccess.Seeding;

/// <summary>
/// Bologna Bilgi Sistemi'nden çıkarılan ders kataloğunu (Seed:CourseCatalogFile) yükler.
/// Tek yarıyıl dersleri fakültenin "2026-2027 Güz", çift yarıyıl dersleri "2026-2027 Bahar" dönemine eklenir;
/// dönem yoksa açılır. Ders koordinatörü (kurum verisindeki e-postasıyla) dersin sorumlusu olur.
/// Fakülte ya da bölüm yoksa (önce kurum verisi yüklenmeli) o bölümün dersleri atlanır; dönemde aynı kodlu ders varsa dokunulmaz.
/// Her dosya bir kez uygulanır (denetim kaydına işlenir).
/// </summary>
public static class BolognaDersAktarici
{
    private const string KayitTuru = "CourseCatalogSeed";
    private const string AkademikYil = "2026-2027";

    public static async Task YukleAsync(IServiceProvider servisler, string? dosya, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dosya)) return;
        var yol = DosyaYolu(dosya) ?? throw new FileNotFoundException($"Ders kataloğu bulunamadı (Seed:CourseCatalogFile): {dosya}");
        var dosyaAdi = Path.GetFileName(yol);

        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<UygulamaDbBaglami>();
        var gunluk = kapsam.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(BolognaDersAktarici));
        if (await db.DenetimKayitlari.AnyAsync(k => k.VarlikTuru == KayitTuru && k.VarlikId == dosyaAdi, ct)) return;

        Katalog katalog;
        await using (var akis = File.OpenRead(yol))
            katalog = await JsonSerializer.DeserializeAsync<Katalog>(akis, new JsonSerializerOptions(JsonSerializerDefaults.Web), ct)
                      ?? throw new InvalidDataException($"Ders kataloğu boş: {yol}");

        var bolumler = await db.Bolumler.Include(b => b.Fakulte).AsNoTracking()
            .ToDictionaryAsync(b => (b.Fakulte.Ad, b.Ad), b => b, ct);
        var kullanicilar = await db.Kullanicilar.Where(k => k.AktifMi && (k.Roller & KullaniciRolleri.OgretimElemani) != 0)
            .ToDictionaryAsync(k => k.Eposta, k => k.Id, ct);
        var kurallar = kapsam.ServiceProvider.GetRequiredService<NotKurallariServisi>();
        var donemler = new Dictionary<(Guid Fakulte, Donem Donem), AkademikDonem>();
        var mevcutKodlar = new Dictionary<Guid, HashSet<string>>();
        int eklenen = 0, atanan = 0, bolumYok = 0;

        foreach (var bolumGrubu in katalog.Bolumler)
        {
            if (!bolumler.TryGetValue((bolumGrubu.Fakulte, bolumGrubu.Bolum), out var bolum))
            {
                bolumYok++;
                continue;
            }
            foreach (var ders in bolumGrubu.Dersler)
            {
                var donem = await DonemAsync(db, kurallar, donemler, bolum.FakulteId, ders.Yariyil % 2 == 0 ? Donem.Bahar : Donem.Guz, ct);
                if (!mevcutKodlar.TryGetValue(donem.Id, out var kodlar))
                {
                    kodlar = db.Entry(donem).State == EntityState.Added
                        ? []
                        : (await db.Dersler.IgnoreQueryFilters().Where(d => d.AkademikDonemId == donem.Id).Select(d => d.Kod).ToListAsync(ct)).ToHashSet();
                    mevcutKodlar[donem.Id] = kodlar;
                }
                if (!kodlar.Add(ders.Kod)) continue;

                var yeni = new Ders
                {
                    Kod = ders.Kod, Ad = ders.Ad, AkademikDonem = donem, BolumId = bolum.Id,
                    Yariyil = ders.Yariyil, Akts = ders.Akts,
                };
                if (ders.Koordinator is { } eposta && kullanicilar.TryGetValue(eposta, out var kullaniciId))
                {
                    yeni.OgretimElemanlari.Add(new DersOgretimElemani { KullaniciId = kullaniciId, Rol = DersRolu.Sorumlu });
                    atanan++;
                }
                db.Dersler.Add(yeni);
                eklenen++;
            }
            // Bellek şişmesin: her bölümden sonra yazılır ve izleme bırakılır.
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            foreach (var anahtar in donemler.Keys.ToList())
                donemler[anahtar] = await db.AkademikDonemler.FirstAsync(d => d.Id == donemler[anahtar].Id, ct);
        }

        var ozet = $"Bologna ders kataloğu yüklendi: {eklenen} ders eklendi, {atanan} derse koordinatörü atandı"
                   + (bolumYok > 0 ? $", {bolumYok} bölüm bulunamadığı için atlandı." : ".");
        db.DenetimKayitlari.Add(new DenetimGunlugu
        {
            GerceklesmeZamani = DateTime.UtcNow, KullaniciEpostasi = "system", Islem = DenetimIslemleri.Olusturma,
            VarlikTuru = KayitTuru, VarlikId = dosyaAdi, Ozet = ozet
        });
        await db.SaveChangesAsync(ct);
        gunluk.LogInformation("{Ozet} ({Dosya})", ozet, dosyaAdi);
    }

    /// <summary>Fakültenin 2026-2027 Güz/Bahar dönemi; yoksa fakültenin güncel not kurallarıyla açılır.</summary>
    private static async Task<AkademikDonem> DonemAsync(UygulamaDbBaglami db, NotKurallariServisi kurallar,
        Dictionary<(Guid, Donem), AkademikDonem> onbellek, Guid fakulteId, Donem donemTuru, CancellationToken ct)
    {
        if (onbellek.TryGetValue((fakulteId, donemTuru), out var donem))
            return donem;
        donem = await db.AkademikDonemler.FirstOrDefaultAsync(d => d.FakulteId == fakulteId && d.Yil == AkademikYil && d.Sezon == donemTuru, ct);
        if (donem is null)
        {
            // Kural yoksa ilk sürümü burada eklenir; aynı fakültenin ikinci dönemi yeniden eklemesin diye hemen yazılır.
            var kural = await kurallar.FakulteninEnSonuAsync(fakulteId, ct);
            donem = new AkademikDonem { FakulteId = fakulteId, Yil = AkademikYil, Sezon = donemTuru, NotlandirmaKuralSetId = kural.Id };
            db.AkademikDonemler.Add(donem);
            await db.SaveChangesAsync(ct);
        }
        return onbellek[(fakulteId, donemTuru)] = donem;
    }

    private static string? DosyaYolu(string dosya) => Path.IsPathRooted(dosya)
        ? File.Exists(dosya) ? dosya : null
        : new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() }.Select(k => Path.Combine(k, dosya)).FirstOrDefault(File.Exists);

    private sealed record Katalog(List<BolumGrubu> Bolumler);
    private sealed record BolumGrubu(string Fakulte, string Bolum, List<DersKaydi> Dersler);
    private sealed record DersKaydi(string Kod, string Ad, decimal? Akts, int Yariyil, string? Koordinator);
}
