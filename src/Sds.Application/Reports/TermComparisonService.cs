using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Outcomes;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <param name="TermOptions">Seçilebilir dönemler (fakültenin veritabanındaki dönemleri, yeniden eskiye).</param>
/// <param name="SelectedTermId">Seçilen önceki dönem; boşsa bütün dönemler.</param>
public record TermComparisonDto(string CourseCode, string CourseName, List<TermColumnDto> Terms, List<OutcomeComparisonRowDto> Outcomes,
    List<string> Notes, List<MeasureDto>? Measures = null, List<TermOptionDto>? TermOptions = null, Guid? SelectedTermId = null);

/// <param name="CourseId">Dersin o dönemdeki kaydı; o dönemde ders yoksa boş.</param>
/// <param name="CanOpen">Kullanıcı o dönemin ders raporunu açabilir (derse erişimi var).</param>
public record TermOptionDto(Guid TermId, string Label, Guid? CourseId, bool IsCurrent, bool CanOpen = false);

/// <summary>
/// 7.3 MÜDEK önlemi: kabul edilen/düzenlenen öneri ya da öğretim elemanının kendi önlemi. Effect, önlemin alındığı
/// dönemdeki çıktı başarısı (Baseline) ile sonraki dönemdeki başarı (NextRate) arasındaki fark (puan).
/// </summary>
public record MeasureDto(Guid Id, string TermLabel, string ExamName, string Text, string? OutcomeCode, decimal? Baseline,
    string Status, string? DecidedBy, DateTime? DecidedAt, string? NextTermLabel, decimal? NextRate, decimal? Effect, string EffectNote,
    List<MeasureEffectDto>? Effects = null);

/// <summary>7.3 "sonraki dönemlerdeki etkileri": önlemin alındığı dönemden sonraki her dönemde çıktı başarısı ve önlem
/// dönemine göre fark (puan). Çıktı o dönemde ölçülmediyse Rate/Effect boştur.</summary>
public record MeasureEffectDto(string TermLabel, decimal? Rate, decimal? Effect);

/// <param name="Label">"2025-2026 Güz" gibi.</param>
/// <param name="Plan">5.4 O dönemin değerlendirme planı ("Vize %40 · Final %60"); dönem sonu başarısı bu planla hesaplandı.</param>
public record TermColumnDto(Guid CourseId, string Label, bool IsCurrent, int StudentCount, decimal WeightedMean, decimal SuccessRate,
    string? Plan = null);

public record OutcomeComparisonRowDto(string Code, string? CurrentDescription, List<OutcomeTermCellDto> Cells);

/// <param name="Change">null: aynı tanım; Changed: tanım farklı; New: o dönemde yoktu; Removed: bu dönemde yok.</param>
public record OutcomeTermCellDto(decimal? SuccessRate, string? Description, string? Change);

/// <summary>
/// 5.4 Önceki dönemlerle karşılaştırma: aynı bölümün aynı kodlu dersinin bütün dönemlerinde dönem sonu başarı ve
/// çıktı başarısı. O dönemdeki çıktı tanımı bugünkünden farklıysa belirtilir (karşılaştırma tanım değiştiği için
/// doğrudan yapılamayabilir). Yalnız özet değerler gösterilir; öğrenci bilgisi yoktur.
/// </summary>
public class TermComparisonService(IAppDbContext db, CourseScope scope, TermReportService terms)
{
    /// <param name="termId">Seçilen dönem: yalnız bu dönem ile dersin bu dönemi karşılaştırılır (boşsa hepsi).</param>
    public async Task<TermComparisonDto> CompareAsync(Guid courseId, CancellationToken ct, Guid? termId = null)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        var current = await visible.Where(c => c.Id == courseId)
                .Select(c => new { c.Id, c.Code, c.Name, c.DepartmentId, c.AcademicTermId, c.Department.FacultyId })
                .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Ders bulunamadı.");

        var peers = (await db.Courses.AsNoTracking()
                .Where(c => c.Code == current.Code && c.DepartmentId == current.DepartmentId)
                .Select(c => new { c.Id, c.AcademicTermId, c.AcademicTerm.Year, c.AcademicTerm.Season })
                .ToListAsync(ct))
            .OrderBy(c => c.Year).ThenBy(c => c.Season).ToList();
        var ids = peers.Select(p => p.Id).ToList();
        var definitions = (await db.LearningOutcomes.AsNoTracking()
                .Where(o => ids.Contains(o.CourseId) && o.ReplacedById == null)
                .Select(o => new { o.CourseId, o.Number, o.Description })
                .ToListAsync(ct))
            .ToLookup(o => o.CourseId);

        var columns = new List<TermColumnDto>();
        var rates = new Dictionary<Guid, Dictionary<string, decimal?>>();
        foreach (var peer in peers)
        {
            var report = await terms.BuildForAsync(db.Courses.AsNoTracking(), peer.Id, ct);
            var plan = report.Course.Plan is { Count: > 0 } items
                ? string.Join(" · ", items.Select(p => $"{(Enum.TryParse<ExamType>(p.Type, out var t) ? Grading.AssessmentPlan.Name(t) : p.Type)}{(p.Count > 1 ? $" ({p.Count})" : "")} %{p.Weight}"))
                : null;
            columns.Add(new TermColumnDto(peer.Id, $"{peer.Year} {Season(peer.Season)}", peer.Id == current.Id,
                report.Summary.StudentCount, report.Summary.WeightedMean, report.Summary.SuccessRate, plan));
            rates[peer.Id] = report.Outcomes.GroupBy(o => o.Code)
                .ToDictionary(g => g.Key, g => g.Any(o => o.SuccessRate is not null)
                    ? (decimal?)decimal.Round(g.Where(o => o.SuccessRate is not null).Average(o => o.SuccessRate!.Value), 1)
                    : null);
        }

        var currentDefs = definitions[current.Id].ToDictionary(o => o.Number, o => o.Description);
        var numbers = definitions.SelectMany(g => g.Select(o => o.Number)).Distinct().Order().ToList();
        var notes = new List<string>();
        var rows = numbers.Select(n =>
        {
            var code = OutcomeService.Code(n);
            var nowText = currentDefs.GetValueOrDefault(n);
            var cells = peers.Select(p =>
            {
                var then = definitions[p.Id].FirstOrDefault(o => o.Number == n)?.Description;
                var change = p.Id == current.Id ? (nowText is null ? "Removed" : null)
                    : then is null ? "New"
                    : nowText is null ? "Removed"
                    : Normalize(then) != Normalize(nowText) ? "Changed" : null;
                return new OutcomeTermCellDto(rates[p.Id].GetValueOrDefault(code), then, change);
            }).ToList();
            foreach (var (cell, i) in cells.Select((c, i) => (c, i)).Where(x => x.c.Change == "Changed"))
                notes.Add($"{code}: {columns[i].Label} döneminde tanım farklıydı (\"{cell.Description}\"); başarı oranları doğrudan karşılaştırılamaz.");
            return new OutcomeComparisonRowDto(code, nowText, cells);
        }).ToList();
        if (peers.Count == 1)
            notes.Add("Bu dersin önceki dönem kaydı yok.");
        // 5.4 Dönem sonu sonuçları her dönemin kendi planıyla hesaplanır; plan farklıysa belirtilir.
        var currentPlan = columns.First(c => c.IsCurrent).Plan;
        foreach (var c in columns.Where(c => !c.IsCurrent && c.Plan != currentPlan))
            notes.Add($"{c.Label} döneminin değerlendirme planı farklıydı ({c.Plan ?? "—"}; bu dönem {currentPlan ?? "—"}); dönem sonu başarıları kendi planlarıyla hesaplandı.");

        // 7.3 Önlemler ve sonraki dönemdeki etkileri.
        var actions = await db.ImprovementActions.AsNoTracking()
            .Where(a => ids.Contains(a.CourseId) && (a.Status == "Accepted" || a.Status == "Edited" || a.Status == "Own"))
            .Select(a => new { a.Id, a.CourseId, a.Text, a.OutcomeNumber, a.BaselineRate, a.Status, a.DecidedByUserId, a.DecidedAt, Exam = a.Exam.Name })
            .ToListAsync(ct);
        var deciders = await db.Users.AsNoTracking().Where(u => actions.Select(a => a.DecidedByUserId).Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var measures = actions.Select(a =>
        {
            var index = peers.FindIndex(p => p.Id == a.CourseId);
            var next = index + 1 < peers.Count ? peers[index + 1] : null;
            var code = a.OutcomeNumber is { } n ? OutcomeService.Code(n) : null;
            decimal? nextRate = next is not null && code is not null ? rates[next.Id].GetValueOrDefault(code) : null;
            decimal? effect = nextRate is { } nr && a.BaselineRate is { } b ? decimal.Round(nr - b, 1) : null;
            var changedDef = next is not null && a.OutcomeNumber is { } on
                && definitions[next.Id].FirstOrDefault(o => o.Number == on)?.Description is { } nd
                && definitions[a.CourseId].FirstOrDefault(o => o.Number == on)?.Description is { } od
                && Normalize(nd) != Normalize(od);
            var note = code is null ? "Önlem bir çıktıya bağlı değil; etki ölçülmez."
                : next is null ? "Sonraki dönem verisi henüz yok."
                : nextRate is null ? "Sonraki dönemde bu çıktı ölçülmedi."
                : effect is null ? "Önlemin alındığı dönemde ölçüm yok."
                : (effect > 0 ? $"{effect:0.#} puan arttı" : effect < 0 ? $"{-effect:0.#} puan azaldı" : "Değişmedi")
                  + (changedDef ? " (çıktı tanımı değişti; dikkatle yorumlanmalı)" : "");
            var effects = code is null ? [] : peers.Skip(index + 1).Select((p, i) =>
            {
                decimal? r = rates[p.Id].TryGetValue(code, out var v) ? v : null;
                return new MeasureEffectDto(columns[index + 1 + i].Label, r,
                    r is { } rv && a.BaselineRate is { } bv ? decimal.Round(rv - bv, 1) : null);
            }).ToList();
            return new MeasureDto(a.Id, columns[index].Label, a.Exam, a.Text, code, a.BaselineRate, a.Status,
                a.DecidedByUserId is { } d ? deciders.GetValueOrDefault(d) : null, a.DecidedAt,
                next is null ? null : columns[index + 1].Label, nextRate, effect, note, effects);
        }).OrderBy(m => m.TermLabel).ThenBy(m => m.OutcomeCode).ToList();

        // Dönem seçici: fakültenin veritabanındaki bütün dönemleri; seçilen dönem bu dönemle yan yana gösterilir.
        var openable = (await visible.Where(c => ids.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct)).ToHashSet();
        var options = (await db.AcademicTerms.AsNoTracking().Where(t => t.FacultyId == current.FacultyId)
                .Select(t => new { t.Id, t.Year, t.Season }).ToListAsync(ct))
            .OrderByDescending(t => t.Year).ThenByDescending(t => t.Season)
            .Select(t => new TermOptionDto(t.Id, $"{t.Year} {Season(t.Season)}", peers.FirstOrDefault(p => p.AcademicTermId == t.Id)?.Id,
                t.Id == current.AcademicTermId))
            .Select(o => o with { CanOpen = o.CourseId is { } cid && openable.Contains(cid) })
            .ToList();
        if (termId is { } selected && selected != current.AcademicTermId)
        {
            var option = options.FirstOrDefault(o => o.TermId == selected) ?? throw new NotFoundException("Dönem bulunamadı.");
            var keep = peers.Select((p, i) => (p, i)).Where(x => x.p.Id == current.Id || x.p.AcademicTermId == selected).Select(x => x.i).ToList();
            var labels = keep.Select(i => columns[i].Label).ToHashSet();
            columns = keep.Select(i => columns[i]).ToList();
            rows = rows.Select(r => r with { Cells = keep.Select(i => r.Cells[i]).ToList() }).ToList();
            notes = notes.Where(n => n == "Bu dersin önceki dönem kaydı yok." || labels.Any(l => n.Contains(l))).ToList();
            if (option.CourseId is null)
                notes.Insert(0, $"{option.Label} döneminde bu ders ({current.Code}) yok.");
            measures = measures.Where(m => labels.Contains(m.TermLabel)).ToList();
        }

        return new TermComparisonDto(current.Code, current.Name, columns, rows, notes, measures, options,
            termId is { } sid && sid != current.AcademicTermId ? sid : null);
    }

    private static string Normalize(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private static string Season(Term t) => t switch { Term.Fall => "Güz", Term.Spring => "Bahar", Term.Summer => "Yaz", _ => t.ToString() };
}
