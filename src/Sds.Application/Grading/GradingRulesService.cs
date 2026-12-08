using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Sürümlü not kuralları (gereksinim 1.5, kabul kriteri 7). Her fakültenin kuralları numaralı sürümlerdir; her dönem
/// bir sürüme bağlıdır. Dekanlık Yönetimi yeni sürümü bir yürürlük dönemiyle yayımlar: o dönem ve sonraki
/// <b>açık</b> dönemler yeni sürüme geçer; kapalı ve arşivdeki dönemler eski sürümde kalır. Raporlar ve harf notları
/// dersin döneminin sürümüyle hesaplanır.
/// </summary>
public class GradingRulesService(IAppDbContext db, ICurrentUser currentUser, OrgScope org, GradingPolicy defaults)
{
    // ---------- Kullanım: hesaplamalar ----------

    /// <summary>Dersin döneminde geçerli kurallar.</summary>
    public async Task<GradingPolicy> ForCourseAsync(Guid courseId, CancellationToken ct)
    {
        var rules = await db.Courses.AsNoTracking().IgnoreQueryFilters()
            .Where(c => c.Id == courseId)
            .Select(c => c.AcademicTerm.GradingRuleSet)
            .FirstOrDefaultAsync(ct);
        return rules is null ? defaults : GradingPolicy.FromRuleSet(rules);
    }

    /// <summary>Fakültenin en son sürümü; hiç sürüm yoksa ayar dosyasının varsayılanlarıyla 1. sürümü oluşturur (kaydetmez).</summary>
    public async Task<GradingRuleSet> LatestForFacultyAsync(Guid facultyId, CancellationToken ct)
    {
        var latest = await db.GradingRuleSets.Where(r => r.FacultyId == facultyId)
            .OrderByDescending(r => r.Version).FirstOrDefaultAsync(ct);
        if (latest is not null)
            return latest;

        var first = new GradingRuleSet { FacultyId = facultyId, Version = 1, Note = "İlk sürüm (varsayılan kurallar)" };
        defaults.WriteTo(first);
        db.GradingRuleSets.Add(first);
        return first;
    }

    // ---------- Dekanlık Yönetimi ----------

    /// <summary>İsteği yapanın fakültesinin sürümleri, yeniden eskiye.</summary>
    public async Task<List<GradingRuleSetDto>> ListAsync(CancellationToken ct)
    {
        var facultyId = (await org.MeAsync(ct)).FacultyId;
        var sets = await db.GradingRuleSets.AsNoTracking()
            .Where(r => r.FacultyId == facultyId)
            .OrderByDescending(r => r.Version)
            .ToListAsync(ct);
        var terms = await db.AcademicTerms.AsNoTracking()
            .Where(t => t.FacultyId == facultyId)
            .Select(t => new { t.Id, t.Year, t.Season, t.Status, t.GradingRuleSetId })
            .ToListAsync(ct);
        var userIds = sets.Where(s => s.CreatedByUserId != null).Select(s => s.CreatedByUserId!.Value).ToList();
        var users = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        string Title(Guid? id) => terms.FirstOrDefault(t => t.Id == id) is { } t
            ? $"{t.Year} {CourseScope.SeasonName(t.Season)}" : "—";

        return sets.Select(s =>
        {
            var policy = GradingPolicy.FromRuleSet(s);
            return new GradingRuleSetDto(s.Id, s.Version, s.Note, s.CreatedAt,
                s.CreatedByUserId is { } u ? users.GetValueOrDefault(u) : null,
                s.EffectiveFromTermId is { } from ? Title(from) : null,
                policy.Bands.ToList(), s.PassingLetter, s.PassingScore, s.MinFinalScore,
                s.DefaultMidtermWeight, s.OutcomeWeakThreshold, s.OutcomeGoodThreshold,
                terms.Where(t => t.GradingRuleSetId == s.Id)
                    .OrderByDescending(t => t.Year).ThenByDescending(t => t.Season)
                    .Select(t => $"{t.Year} {CourseScope.SeasonName(t.Season)} ({StatusName(t.Status)})")
                    .ToList(),
                policy.EffectiveDefaultPlan.Select(p => new Reports.PlanItemDto(p.Type.ToString(), p.Weight, p.Count)).ToList(),
                s.EffectiveDate);
        }).ToList();
    }

    /// <summary>Yeni sürüm yayımlar ve yürürlük dönemi ile sonraki açık dönemlere uygular.</summary>
    public async Task<GradingRuleSetDto> PublishAsync(GradingRulesRequest request, CancellationToken ct)
    {
        var facultyId = await org.RequireDeanFacultyAsync(ct);
        Validate(request);

        var from = await db.AcademicTerms.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.ApplyFromTermId, ct);
        if (from is null || from.FacultyId != facultyId)
            throw new BadRequestException("Yürürlük dönemi fakültenin dönemlerinden biri olmalı.", nameof(request.ApplyFromTermId));
        if (from.Status != TermStatus.Open)
            throw new BadRequestException("Yürürlük dönemi açık olmalı; kapalı ve arşivdeki dönemlerin kuralları değişmez.",
                nameof(request.ApplyFromTermId));

        var latest = await LatestForFacultyAsync(facultyId, ct);
        var version = new GradingRuleSet
        {
            FacultyId = facultyId,
            Version = latest.Version + 1,
            EffectiveFromTermId = from.Id,
            EffectiveDate = request.EffectiveDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Note = request.Note.Trim(),
            CreatedByUserId = currentUser.UserId
        };
        new GradingPolicy
        {
            LetterGrades = request.LetterGrades.Select(b => b with { Letter = b.Letter.Trim().ToUpperInvariant() }).ToList(),
            PassingLetter = request.PassingLetter.Trim().ToUpperInvariant(),
            PassingScore = request.PassingScore,
            MinFinalScore = request.MinFinalScore,
            DefaultMidtermWeight = request.DefaultMidtermWeight,
            DefaultPlan = request.DefaultPlan is { Count: > 0 } dp ? AssessmentPlan.Validate(dp.Select(ToComponent)) : null,
            OutcomeWeakThreshold = request.OutcomeWeakThreshold,
            OutcomeGoodThreshold = request.OutcomeGoodThreshold
        }.WriteTo(version);
        db.GradingRuleSets.Add(version);

        var openTerms = await db.AcademicTerms
            .Where(t => t.FacultyId == facultyId && t.Status == TermStatus.Open)
            .ToListAsync(ct);
        foreach (var term in openTerms.Where(t => IsSameOrLater(t, from)))
            term.GradingRuleSetId = version.Id;

        await db.SaveChangesAsync(ct);
        return (await ListAsync(ct)).First(s => s.Id == version.Id);
    }

    // ---------- Yardımcılar ----------

    /// <summary>Plan satırı → bileşen; bilinmeyen tür 400.</summary>
    public static AssessmentComponent ToComponent(Reports.PlanItemDto c) =>
        Enum.TryParse<ExamType>(c.Type, true, out var t) && Enum.IsDefined(t)
            ? new AssessmentComponent(t, c.Weight, c.Count)
            : throw new BadRequestException($"Bilinmeyen bileşen: {c.Type}.", "plan");

    /// <summary>Dönem sırası: önce akademik yıl, sonra Güz → Bahar → Yaz.</summary>
    public static bool IsSameOrLater(AcademicTerm term, AcademicTerm from) =>
        string.CompareOrdinal(term.Year, from.Year) is var c && (c > 0 || (c == 0 && term.Season >= from.Season));

    private static void Validate(GradingRulesRequest r)
    {
        var bands = r.LetterGrades;
        if (bands.Count is < 2 or > 20)
            throw new BadRequestException("En az 2, en fazla 20 harf aralığı olmalı.", nameof(r.LetterGrades));
        var letters = bands.Select(b => b.Letter.Trim().ToUpperInvariant()).ToList();
        if (letters.Any(l => l.Length is 0 or > 4))
            throw new BadRequestException("Harf notu 1-4 karakter olmalı.", nameof(r.LetterGrades));
        if (letters.Distinct().Count() != letters.Count)
            throw new BadRequestException("Aynı harf notu birden fazla kez kullanılamaz.", nameof(r.LetterGrades));
        if (bands.Any(b => b.Min is < 0 or > 100) || bands.Select(b => b.Min).Distinct().Count() != bands.Count)
            throw new BadRequestException("Alt sınırlar 0-100 arasında ve farklı olmalı.", nameof(r.LetterGrades));
        if (bands.All(b => b.Min != 0))
            throw new BadRequestException("En düşük harfin alt sınırı 0 olmalı.", nameof(r.LetterGrades));
        if (bands.Any(b => b.Coefficient is < 0 or > 10))
            throw new BadRequestException("Katsayılar 0-10 arasında olmalı.", nameof(r.LetterGrades));
        if (!letters.Contains(r.PassingLetter.Trim().ToUpperInvariant()))
            throw new BadRequestException("Geçer harf, harf aralıklarından biri olmalı.", nameof(r.PassingLetter));
        if (r.OutcomeWeakThreshold >= r.OutcomeGoodThreshold)
            throw new BadRequestException("\"Yetersiz\" eşiği \"Yeterli\" eşiğinden küçük olmalı.", nameof(r.OutcomeWeakThreshold));
    }

    private static string StatusName(TermStatus s) => s switch
    {
        TermStatus.Open => "Açık",
        TermStatus.Closed => "Kapalı",
        _ => "Arşiv"
    };
}
