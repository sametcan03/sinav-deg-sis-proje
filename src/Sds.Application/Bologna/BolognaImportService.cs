using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Bologna;

/// <summary>
/// "Bologna'dan Dersleri Getir" (yönerge §2, gereksinim 2.2): Bölüm Başkanlığı, Bologna bilgi paketinden alınan ders ve
/// öğrenme çıktısı listesini (Excel/CSV) yükler. Sistem dosyayı bölümün seçilen dönemdeki dersleriyle karşılaştırır;
/// değişiklikler ancak onaylanınca uygulanır. Eski kayıtlar bozulmaz: soruya bağlanmış öğrenme çıktısı değişirse yeni
/// sürümü açılır, eski sınavlar eski sürümde kalır (2.3); Bologna'da artık olmayan çıktı silinmez (yalnızca bildirilir).
/// Dosya biçimi (tek sayfa, her satır bir çıktı): Ders Kodu | Ders Adı | Yarıyıl | Kredi | AKTS | ÖÇ No | Öğrenme Çıktısı.
/// Ders bilgileri dersin ilk satırından okunur.
/// </summary>
public class BolognaImportService(IAppDbContext db, OrgScope org, ISpreadsheetReader reader, GradingRulesService rules)
{
    public Task<BolognaPreviewDto> PreviewAsync(Guid departmentId, Guid termId, string fileName, byte[] data, CancellationToken ct)
    {
        var (courses, warnings) = Parse(fileName, data);
        return PreviewAsync(departmentId, termId, courses, warnings, ct);
    }

    public Task<BolognaApplyResultDto> ApplyAsync(Guid departmentId, Guid termId, string fileName, byte[] data, CancellationToken ct)
    {
        var (courses, warnings) = Parse(fileName, data);
        return ApplyAsync(departmentId, termId, courses, warnings, ct);
    }

    /// <summary>
    /// Kaynaktan bağımsız karşılaştırma. Üniversitenin Bologna API'si geldiğinde, onun yanıtını <see cref="BolognaCourse"/>
    /// listesine çeviren bir istemci buraya bağlanır; karşılaştırma, onay ve sürümleme kuralları dosyayla aynıdır.
    /// </summary>
    public async Task<BolognaPreviewDto> PreviewAsync(Guid departmentId, Guid termId, List<BolognaCourse> courses, List<string> warnings,
        CancellationToken ct)
    {
        await EnsureAllowedAsync(departmentId, termId, ct);
        return await CompareAsync(departmentId, termId, courses, warnings, ct);
    }

    /// <summary>Karşılaştırmayı yeniden yapar ve değişiklikleri uygular.</summary>
    public async Task<BolognaApplyResultDto> ApplyAsync(Guid departmentId, Guid termId, List<BolognaCourse> parsed, List<string> warnings,
        CancellationToken ct)
    {
        await EnsureAllowedAsync(departmentId, termId, ct);
        var preview = await CompareAsync(departmentId, termId, parsed, warnings, ct);
        var defaultPlan = await Courses.CourseService.DefaultPlanAsync(db, termId, ct);

        int created = 0, updated = 0, added = 0, changedOutcomes = 0, kept = 0;
        foreach (var change in preview.Courses.Where(c => c.Status != "Same"))
        {
            var source = parsed.First(p => p.Code == change.Code);
            Course course;
            if (change.CourseId is { } id)
            {
                course = await db.Courses.FirstAsync(c => c.Id == id, ct);
                updated++;
            }
            else
            {
                course = new Course
                {
                    Code = source.Code, DepartmentId = departmentId, AcademicTermId = termId,
                    MidtermWeight = AssessmentPlan.MidtermWeightOf(defaultPlan), AssessmentPlan = AssessmentPlan.Serialize(defaultPlan)
                };
                db.Courses.Add(course);
                created++;
            }
            course.Name = source.Name;
            course.Semester = source.Semester;
            course.Credit = source.Credit;
            course.Ects = source.Ects;

            var existing = change.CourseId is { } cid
                ? await db.LearningOutcomes.Where(o => o.CourseId == cid && o.ReplacedById == null).ToDictionaryAsync(o => o.Number, ct)
                : [];
            foreach (var o in change.Outcomes)
            {
                switch (o.Kind)
                {
                    case "Added":
                        db.LearningOutcomes.Add(new LearningOutcome
                            { CourseId = course.Id, Number = o.Number, Description = o.NewDescription!, Source = OutcomeSource.Bologna });
                        added++;
                        break;
                    case "Changed":
                        existing[o.Number].Description = o.NewDescription!;
                        existing[o.Number].Source = OutcomeSource.Bologna;
                        changedOutcomes++;
                        break;
                    case "Versioned":
                        // Soruya bağlı: eski sürüm eski sınavlarda kalır, yeni sürüm açılır (gereksinim 2.3).
                        Outcomes.OutcomeService.Revise(db, existing[o.Number], o.NewDescription!, OutcomeSource.Bologna);
                        kept++;
                        break;
                }
            }
        }
        await db.SaveChangesAsync(ct);
        return new BolognaApplyResultDto(created, updated, added, changedOutcomes, kept, preview.Warnings);
    }

    // ---------- Karşılaştırma ----------

    private async Task<BolognaPreviewDto> CompareAsync(
        Guid departmentId, Guid termId, List<BolognaCourse> parsed, List<string> warnings, CancellationToken ct)
    {
        var codes = parsed.Select(p => p.Code).ToList();
        var current = await db.Courses.AsNoTracking()
            .Where(c => c.DepartmentId == departmentId && c.AcademicTermId == termId && codes.Contains(c.Code))
            .ToDictionaryAsync(c => c.Code, ct);
        var ids = current.Values.Select(c => c.Id).ToList();
        var outcomes = (await db.LearningOutcomes.AsNoTracking()
                .Where(o => ids.Contains(o.CourseId) && o.ReplacedById == null)
                .Select(o => new
                {
                    o.CourseId, o.Number, o.Description,
                    Linked = db.QuestionOutcomes.Count(q => q.LearningOutcomeId == o.Id)
                })
                .ToListAsync(ct))
            .ToLookup(o => o.CourseId);

        // Başka bölümde aynı kodla ders varsa çakışma uyarısı.
        var elsewhere = await db.Courses.AsNoTracking()
            .Where(c => c.AcademicTermId == termId && c.DepartmentId != departmentId && codes.Contains(c.Code))
            .Select(c => c.Code).ToListAsync(ct);
        foreach (var code in elsewhere)
            warnings.Add($"{code}: bu dönemde başka bölümde aynı kodla ders var; atlandı.");

        var result = new List<CourseChangeDto>();
        foreach (var p in parsed.Where(p => !elsewhere.Contains(p.Code)))
        {
            if (!current.TryGetValue(p.Code, out var c))
            {
                result.Add(new CourseChangeDto(p.Code, p.Name, "New", null, [],
                    p.Outcomes.Select(o => new OutcomeChangeDto(o.Number, "Added", null, o.Description, 0)).ToList()));
                continue;
            }

            var fields = new List<string>();
            void Field(string label, string? oldValue, string? newValue)
            {
                if ((oldValue ?? "") != (newValue ?? ""))
                    fields.Add($"{label}: {(string.IsNullOrEmpty(oldValue) ? "—" : oldValue)} → {(string.IsNullOrEmpty(newValue) ? "—" : newValue)}");
            }
            Field("Ad", c.Name, p.Name);
            Field("Yarıyıl", c.Semester?.ToString(), p.Semester?.ToString());
            Field("Kredi", N(c.Credit), N(p.Credit));
            Field("AKTS", N(c.Ects), N(p.Ects));

            var mine = outcomes[c.Id].ToDictionary(o => o.Number);
            var changes = new List<OutcomeChangeDto>();
            foreach (var o in p.Outcomes)
            {
                if (!mine.TryGetValue(o.Number, out var old))
                    changes.Add(new OutcomeChangeDto(o.Number, "Added", null, o.Description, 0));
                else if (old.Description.Trim() != o.Description)
                    changes.Add(new OutcomeChangeDto(o.Number, old.Linked > 0 ? "Versioned" : "Changed", old.Description, o.Description, old.Linked));
            }
            foreach (var old in mine.Values.Where(m => p.Outcomes.All(o => o.Number != m.Number)))
                changes.Add(new OutcomeChangeDto(old.Number, "Removed", old.Description, null, old.Linked));

            var status = fields.Count > 0 || changes.Any(x => x.Kind is "Added" or "Changed" or "Versioned") ? "Changed" : "Same";
            result.Add(new CourseChangeDto(p.Code, p.Name, status, c.Id, fields, changes.OrderBy(x => x.Number).ToList()));
        }
        return new BolognaPreviewDto(departmentId, termId, result.OrderBy(r => r.Code).ToList(), warnings);
    }

    // ---------- Dosya ----------

    private (List<BolognaCourse> Courses, List<string> Warnings) Parse(string fileName, byte[] data)
    {
        var table = SheetTable.Read(reader, fileName, data, ["Ders Kodu", "Kod"], ["Ders Adı", "Ad"]);
        int? code = table.Column("Ders Kodu", "Kod"), name = table.Column("Ders Adı", "Ad"),
            semester = table.Column("Yarıyıl", "Yariyil", "Dönem"), credit = table.Column("Kredi"),
            ects = table.Column("AKTS", "ECTS"), number = table.Column("ÖÇ No", "OC No", "Çıktı No"),
            text = table.Column("Öğrenme Çıktısı", "Öğrenme Çıktıları", "Çıktı");

        var warnings = new List<string>();
        var courses = new Dictionary<string, (BolognaCourse Course, List<BolognaOutcome> Outcomes)>();
        foreach (var (row, cells) in table.DataRows())
        {
            var c = SheetTable.Cell(cells, code).ToUpperInvariant().Replace(" ", "");
            if (c.Length == 0) { warnings.Add($"Satır {row}: ders kodu boş, atlandı."); continue; }
            if (c.Length > 20) { warnings.Add($"Satır {row}: ders kodu 20 karakterden uzun, atlandı."); continue; }

            if (!courses.TryGetValue(c, out var entry))
            {
                var n = SheetTable.Cell(cells, name);
                if (n.Length == 0) { warnings.Add($"Satır {row}: {c} dersinin adı boş, atlandı."); continue; }
                entry = (new BolognaCourse(c, n, Int(SheetTable.Cell(cells, semester)), Dec(SheetTable.Cell(cells, credit)),
                    Dec(SheetTable.Cell(cells, ects)), []), []);
                courses[c] = entry;
            }

            var t = SheetTable.Cell(cells, text);
            if (t.Length == 0) continue;
            var no = Int(SheetTable.Cell(cells, number)) ?? entry.Outcomes.Count + 1;
            if (entry.Outcomes.Any(o => o.Number == no)) { warnings.Add($"Satır {row}: {c} ÖÇ{no} iki kez var, ilki alındı."); continue; }
            entry.Outcomes.Add(new BolognaOutcome(no, t.Length > 1000 ? t[..1000] : t));
        }
        if (courses.Count == 0)
            throw new BadRequestException("Dosyada ders bulunamadı.");
        return (courses.Values.Select(e => e.Course with { Outcomes = e.Outcomes.OrderBy(o => o.Number).ToList() }).ToList(), warnings);
    }

    private static int? Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    private static decimal? Dec(string s) =>
        decimal.TryParse(s.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
    private static string? N(decimal? d) => d?.ToString("0.##", CultureInfo.InvariantCulture);

    // ---------- Yetki ----------

    /// <summary>Bölümün Bölüm Başkanlığı, fakültenin açık dönemi.</summary>
    private async Task EnsureAllowedAsync(Guid departmentId, Guid termId, CancellationToken ct)
    {
        await org.EnsureHeadOfAsync(departmentId, ct, "Bologna'dan ders aktarımını bölümün Bölüm Başkanlığı yapar.");
        var facultyId = await org.FacultyOfDepartmentAsync(departmentId, ct);
        var term = await db.AcademicTerms.AsNoTracking().FirstOrDefaultAsync(t => t.Id == termId, ct);
        if (term is null || term.FacultyId != facultyId)
            throw new BadRequestException("Dönem bulunamadı ya da bölümün fakültesine ait değil.", "AcademicTermId");
        if (term.Status != TermStatus.Open)
            throw new BadRequestException("Aktarım yalnızca açık döneme yapılır.", "AcademicTermId");
    }
}
