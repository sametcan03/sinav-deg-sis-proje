using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Outcomes;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

public record TermComparisonDto(string CourseCode, string CourseName, List<TermColumnDto> Terms, List<OutcomeComparisonRowDto> Outcomes,
    List<string> Notes);

/// <param name="Label">"2025-2026 Güz" gibi.</param>
public record TermColumnDto(Guid CourseId, string Label, bool IsCurrent, int StudentCount, decimal WeightedMean, decimal SuccessRate);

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
    public async Task<TermComparisonDto> CompareAsync(Guid courseId, CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        var current = await visible.Where(c => c.Id == courseId)
                .Select(c => new { c.Id, c.Code, c.Name, c.DepartmentId })
                .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Ders bulunamadı.");

        var peers = (await db.Courses.AsNoTracking()
                .Where(c => c.Code == current.Code && c.DepartmentId == current.DepartmentId)
                .Select(c => new { c.Id, c.AcademicTerm.Year, c.AcademicTerm.Season })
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
            columns.Add(new TermColumnDto(peer.Id, $"{peer.Year} {Season(peer.Season)}", peer.Id == current.Id,
                report.Summary.StudentCount, report.Summary.WeightedMean, report.Summary.SuccessRate));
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

        return new TermComparisonDto(current.Code, current.Name, columns, rows, notes);
    }

    private static string Normalize(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private static string Season(Term t) => t switch { Term.Fall => "Güz", Term.Spring => "Bahar", Term.Summer => "Yaz", _ => t.ToString() };
}
