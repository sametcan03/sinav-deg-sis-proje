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
        var db = kapsam.ServiceProvider.GetRequiredService<AppDbContext>();
        var gunluk = kapsam.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(BolognaDersAktarici));
        if (await db.AuditLogs.AnyAsync(k => k.EntityType == KayitTuru && k.EntityId == dosyaAdi, ct)) return;

        Katalog katalog;
        await using (var akis = File.OpenRead(yol))
            katalog = await JsonSerializer.DeserializeAsync<Katalog>(akis, new JsonSerializerOptions(JsonSerializerDefaults.Web), ct)
                      ?? throw new InvalidDataException($"Ders kataloğu boş: {yol}");

        var bolumler = await db.Departments.Include(b => b.Faculty).AsNoTracking()
            .ToDictionaryAsync(b => (b.Faculty.Name, b.Name), b => b, ct);
        var kullanicilar = await db.Users.Where(k => k.IsActive && (k.Roles & UserRoles.Instructor) != 0)
            .ToDictionaryAsync(k => k.Email, k => k.Id, ct);
        var kurallar = kapsam.ServiceProvider.GetRequiredService<GradingRulesService>();
        var donemler = new Dictionary<(Guid Fakulte, Term Donem), AcademicTerm>();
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
                var donem = await DonemAsync(db, kurallar, donemler, bolum.FacultyId, ders.Yariyil % 2 == 0 ? Term.Spring : Term.Fall, ct);
                if (!mevcutKodlar.TryGetValue(donem.Id, out var kodlar))
                {
                    kodlar = db.Entry(donem).State == EntityState.Added
                        ? []
                        : (await db.Courses.IgnoreQueryFilters().Where(d => d.AcademicTermId == donem.Id).Select(d => d.Code).ToListAsync(ct)).ToHashSet();
                    mevcutKodlar[donem.Id] = kodlar;
                }
                if (!kodlar.Add(ders.Kod)) continue;

                var yeni = new Course
                {
                    Code = ders.Kod, Name = ders.Ad, AcademicTerm = donem, DepartmentId = bolum.Id,
                    Semester = ders.Yariyil, Ects = ders.Akts,
                };
                if (ders.Koordinator is { } eposta && kullanicilar.TryGetValue(eposta, out var kullaniciId))
                {
                    yeni.Instructors.Add(new CourseInstructor { UserId = kullaniciId, Role = CourseRole.Responsible });
                    atanan++;
                }
                db.Courses.Add(yeni);
                eklenen++;
            }
            // Bellek şişmesin: her bölümden sonra yazılır ve izleme bırakılır.
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
            foreach (var anahtar in donemler.Keys.ToList())
                donemler[anahtar] = await db.AcademicTerms.FirstAsync(d => d.Id == donemler[anahtar].Id, ct);
        }

        var ozet = $"Bologna ders kataloğu yüklendi: {eklenen} ders eklendi, {atanan} derse koordinatörü atandı"
                   + (bolumYok > 0 ? $", {bolumYok} bölüm bulunamadığı için atlandı." : ".");
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.UtcNow, UserEmail = "system", Action = AuditActions.Create,
            EntityType = KayitTuru, EntityId = dosyaAdi, Summary = ozet
        });
        await db.SaveChangesAsync(ct);
        gunluk.LogInformation("{Ozet} ({Dosya})", ozet, dosyaAdi);
    }

    /// <summary>Fakültenin 2026-2027 Güz/Bahar dönemi; yoksa fakültenin güncel not kurallarıyla açılır.</summary>
    private static async Task<AcademicTerm> DonemAsync(AppDbContext db, GradingRulesService kurallar,
        Dictionary<(Guid, Term), AcademicTerm> onbellek, Guid fakulteId, Term donemTuru, CancellationToken ct)
    {
        if (onbellek.TryGetValue((fakulteId, donemTuru), out var donem))
            return donem;
        donem = await db.AcademicTerms.FirstOrDefaultAsync(d => d.FacultyId == fakulteId && d.Year == AkademikYil && d.Season == donemTuru, ct);
        if (donem is null)
        {
            // Kural yoksa ilk sürümü burada eklenir; aynı fakültenin ikinci dönemi yeniden eklemesin diye hemen yazılır.
            var kural = await kurallar.LatestForFacultyAsync(fakulteId, ct);
            donem = new AcademicTerm { FacultyId = fakulteId, Year = AkademikYil, Season = donemTuru, GradingRuleSetId = kural.Id };
            db.AcademicTerms.Add(donem);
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
