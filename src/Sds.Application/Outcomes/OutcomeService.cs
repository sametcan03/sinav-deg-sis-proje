using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Outcomes;

/// <summary>
/// Derse ait öğrenme çıktıları (kazanımlar). Okuma: dersi görebilen herkes.
/// Değişiklik: dersin sorumlu öğretim elemanı (ders ayarıdır; yardımcı değiştiremez). Soruya bağlanmış kazanım silinemez.
/// </summary>
public partial class OutcomeService(IAppDbContext db, CourseScope scope, IDocumentTextExtractor extractor)
{
    private const int MaxOutcomes = 100;
    private const int MaxDescription = 1000;

    public static string Code(int number) => $"ÖÇ{number}";

    /// <summary>
    /// Çıktının yeni sürümünü açar: eski kayıt sorulara bağlı kalır ve "yerini aldı" olarak işaretlenir, yeni kayıt aynı
    /// numarayla güncel olur. Kaydetmek çağıranın işidir.
    /// </summary>
    public static LearningOutcome Revise(IAppDbContext db, LearningOutcome old, string description, OutcomeSource source)
    {
        var next = new LearningOutcome
        {
            CourseId = old.CourseId, Number = old.Number, Description = description, Source = source, Version = old.Version + 1
        };
        old.ReplacedById = next.Id;
        old.ReplacedAt = DateTime.UtcNow;
        db.LearningOutcomes.Add(next);
        return next;
    }

    public async Task<List<LearningOutcomeDto>> ListAsync(Guid courseId, CancellationToken ct)
    {
        await EnsureVisibleAsync(courseId, ct);
        return await db.LearningOutcomes.AsNoTracking()
            .Where(o => o.CourseId == courseId && o.ReplacedById == null)
            .OrderBy(o => o.Number)
            .Select(o => new LearningOutcomeDto(o.Id, o.Number, "ÖÇ" + o.Number, o.Description, o.Source.ToString(),
                db.QuestionOutcomes.Count(q => q.LearningOutcomeId == o.Id && q.Status != LinkStatus.Rejected)))
            .ToListAsync(ct);
    }

    public async Task<LearningOutcomeDto> CreateAsync(Guid courseId, LearningOutcomeRequest request, CancellationToken ct)
    {
        await EnsureManageableAsync(courseId, ct);
        if (await db.LearningOutcomes.CountAsync(o => o.CourseId == courseId && o.ReplacedById == null, ct) >= MaxOutcomes)
            throw new BadRequestException($"Bir dersin en fazla {MaxOutcomes} kazanımı olabilir.");

        var number = request.Number ?? await NextNumberAsync(courseId, ct);
        await EnsureNumberFreeAsync(courseId, number, null, ct);

        var outcome = new LearningOutcome
        {
            CourseId = courseId, Number = number, Description = request.Description.Trim(), Source = request.Source
        };
        db.LearningOutcomes.Add(outcome);
        await db.SaveChangesAsync(ct);
        return (await ListAsync(courseId, ct)).First(o => o.Id == outcome.Id);
    }

    public async Task<LearningOutcomeDto> UpdateAsync(Guid courseId, Guid id, LearningOutcomeRequest request, CancellationToken ct)
    {
        await EnsureManageableAsync(courseId, ct);
        var outcome = await db.LearningOutcomes.FirstOrDefaultAsync(o => o.Id == id && o.CourseId == courseId && o.ReplacedById == null, ct)
            ?? throw new NotFoundException("Kazanım bulunamadı.");

        var number = request.Number ?? outcome.Number;
        var description = request.Description.Trim();
        var linked = await db.QuestionOutcomes.AnyAsync(q => q.LearningOutcomeId == id, ct);
        if (linked && number != outcome.Number)
            throw new BadRequestException("Soruya bağlı öğrenme çıktısının numarası değiştirilemez.", nameof(request.Number));
        await EnsureNumberFreeAsync(courseId, number, id, ct);

        if (linked && description != outcome.Description)
        {
            // Eski sınavlar eski metne bağlı kalır; değişiklik yeni sürümdür (yönerge §6, kabul kriteri 3).
            var next = Revise(db, outcome, description, request.Source);
            await db.SaveChangesAsync(ct);
            return (await ListAsync(courseId, ct)).First(o => o.Id == next.Id);
        }
        outcome.Number = number;
        outcome.Description = description;
        outcome.Source = request.Source;
        await db.SaveChangesAsync(ct);
        return (await ListAsync(courseId, ct)).First(o => o.Id == id);
    }

    public async Task DeleteAsync(Guid courseId, Guid id, CancellationToken ct)
    {
        await EnsureManageableAsync(courseId, ct);
        var outcome = await db.LearningOutcomes.FirstOrDefaultAsync(o => o.Id == id && o.CourseId == courseId && o.ReplacedById == null, ct)
            ?? throw new NotFoundException("Kazanım bulunamadı.");
        if (await db.QuestionOutcomes.AnyAsync(q => q.LearningOutcomeId == id, ct))
            throw new ConflictException("Kazanım sınav sorularına bağlı; önce eşleştirmeleri kaldırın.");

        db.LearningOutcomes.Remove(outcome);
        await db.SaveChangesAsync(ct);
    }

    public async Task<OutcomeImportResultDto> ImportFileAsync(
        Guid courseId, string fileName, byte[] data, bool replace, OutcomeSource source, CancellationToken ct)
    {
        await EnsureManageableAsync(courseId, ct);
        string text;
        try
        {
            text = extractor.Extract(fileName, data).Text;
        }
        catch (NotSupportedException ex)
        {
            throw new BadRequestException(ex.Message);
        }
        return await ImportAsync(courseId, new OutcomeImportRequest { Text = text, Replace = replace, Source = source }, ct);
    }

    public async Task<OutcomeImportResultDto> ImportAsync(Guid courseId, OutcomeImportRequest request, CancellationToken ct)
    {
        await EnsureManageableAsync(courseId, ct);
        var parsed = Parse(request.Text);
        if (parsed.Count == 0)
            throw new BadRequestException("Metinde kazanım bulunamadı.");
        if (parsed.Count > MaxOutcomes)
            throw new BadRequestException($"En fazla {MaxOutcomes} kazanım içe aktarılabilir.");
        if (parsed.GroupBy(p => p.Number).FirstOrDefault(g => g.Count() > 1) is { } dup)
            throw new BadRequestException($"{Code(dup.Key)} metinde birden fazla kez geçiyor.");

        var existing = await db.LearningOutcomes.Where(o => o.CourseId == courseId && o.ReplacedById == null).ToListAsync(ct);
        var deleted = 0;
        if (request.Replace)
        {
            var ids = existing.Select(o => o.Id).ToList();
            if (await db.QuestionOutcomes.AnyAsync(q => ids.Contains(q.LearningOutcomeId), ct))
                throw new ConflictException("Mevcut kazanımlar sınav sorularına bağlı; tümü değiştirilemez. Değiştirmeden (güncelleyerek) içe aktarın.");
            db.LearningOutcomes.RemoveRange(existing);
            deleted = existing.Count;
            await db.SaveChangesAsync(ct);
            existing = [];
        }
        else if (existing.Select(o => o.Number).Union(parsed.Select(p => p.Number)).Count() > MaxOutcomes)
            throw new BadRequestException($"Bir dersin en fazla {MaxOutcomes} kazanımı olabilir.");

        var byNumber = existing.ToDictionary(o => o.Number);
        int created = 0, updated = 0;
        foreach (var (number, description) in parsed)
        {
            if (byNumber.TryGetValue(number, out var outcome))
            {
                if (outcome.Description != description || outcome.Source != request.Source)
                    updated++;
                outcome.Description = description;
                outcome.Source = request.Source;
            }
            else
            {
                db.LearningOutcomes.Add(new LearningOutcome
                {
                    CourseId = courseId, Number = number, Description = description, Source = request.Source
                });
                created++;
            }
        }
        await db.SaveChangesAsync(ct);
        return new OutcomeImportResultDto(created, updated, deleted, await ListAsync(courseId, ct));
    }

    /// <summary>Metni (numara, açıklama) listesine çevirir.</summary>
    public static List<(int Number, string Description)> Parse(string text)
    {
        var lines = text.Replace("\r", "").Split('\n')
            .Select(l => Bullet().Replace(l.Trim(), ""))
            .Where(l => l.Length > 0)
            .ToList();

        var numbered = lines.Select(l => Numbered().Match(l)).ToList();
        var result = new List<(int Number, string Description)>();
        if (numbered.Any(m => m.Success))
        {
            foreach (var (line, match) in lines.Zip(numbered))
            {
                if (match.Success)
                    result.Add((int.Parse(match.Groups["n"].Value), match.Groups["d"].Value.Trim()));
                else if (result.Count > 0)
                    // Numarasız satır: önceki kazanımın devamı (PDF'te bölünen satırlar).
                    result[^1] = (result[^1].Number, $"{result[^1].Description} {line}");
            }
        }
        else
        {
            result.AddRange(lines.Select((l, i) => (i + 1, l)));
        }

        return result
            .Select(r => (r.Number, Description: Whitespace().Replace(r.Description, " ").Trim()))
            .Where(r => r.Description.Length >= 3)
            .Select(r => (r.Number, r.Description.Length > MaxDescription ? r.Description[..MaxDescription] : r.Description))
            .ToList();
    }

    [GeneratedRegex(@"^(?:[-•*▪●]\s*)")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"^(?:(?:ÖÇ|ÖK|DÖÇ|LO|K|Kazanım|Öğrenme\s+Çıktısı)\s*-?\s*)?(?<n>\d{1,3})\s*[\.\):\-–]\s*(?<d>\S.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex Numbered();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    private async Task<int> NextNumberAsync(Guid courseId, CancellationToken ct) =>
        (await db.LearningOutcomes.Where(o => o.CourseId == courseId).MaxAsync(o => (int?)o.Number, ct) ?? 0) + 1;

    private async Task EnsureNumberFreeAsync(Guid courseId, int number, Guid? excludeId, CancellationToken ct)
    {
        if (await db.LearningOutcomes.AnyAsync(o => o.CourseId == courseId && o.Number == number && o.Id != excludeId && o.ReplacedById == null, ct))
            throw new ConflictException($"{Code(number)} zaten var.");
    }

    private async Task EnsureVisibleAsync(Guid courseId, CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        if (!await visible.AnyAsync(c => c.Id == courseId, ct))
            throw new NotFoundException("Ders bulunamadı.");
    }

    private async Task EnsureManageableAsync(Guid courseId, CancellationToken ct)
    {
        await scope.EnsureResponsibleAsync(courseId, ct, "Öğrenme çıktılarını yalnızca dersin sorumlu öğretim elemanı değiştirebilir.");
    }
}
