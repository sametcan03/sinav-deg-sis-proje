using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Terms;

/// <summary>
/// Akademik dönemler fakülteye bağlıdır. Fakültenin Dekanlık Yönetimi dönem açar, kapatır, yeniden açar ve arşivler;
/// fakültedeki herkes dönemleri görür.
/// Durum akışı: Açık ⇄ Kapalı → Arşiv. Arşiv geri alınmaz. Kapalı ve arşivdeki dönemin dersleri ve sınavları
/// değiştirilemez (bkz. <see cref="Courses.CourseScope.EnsureTermOpenAsync"/>).
/// </summary>
public class AcademicTermService(IAppDbContext db, OrgScope org, Grading.GradingRulesService rules)
{
    /// <summary>İsteği yapanın fakültesinin dönemleri.</summary>
    public async Task<List<AcademicTermDto>> ListAsync(CancellationToken ct)
    {
        var facultyId = (await org.MeAsync(ct)).FacultyId;
        return (await db.AcademicTerms.AsNoTracking()
            .Where(t => t.FacultyId == facultyId)
            .Select(t => new
            {
                t.Id, t.Year, t.Season, t.Status, CourseCount = t.Courses.Count(c => !c.IsDeleted),
                t.CreatedAt, t.ClosedAt, t.ArchivedAt
            })
            .ToListAsync(ct))
        .OrderByDescending(t => t.Year).ThenByDescending(t => t.Season)
        .Select(t => new AcademicTermDto(t.Id, t.Year, t.Season.ToString(), t.Status.ToString(), t.CourseCount,
            t.CreatedAt, t.ClosedAt, t.ArchivedAt))
        .ToList();
    }

    public async Task<AcademicTermDto> GetAsync(Guid id, CancellationToken ct) =>
        (await ListAsync(ct)).FirstOrDefault(t => t.Id == id) ?? throw new NotFoundException("Dönem bulunamadı.");

    public async Task<AcademicTermDto> CreateAsync(AcademicTermRequest request, CancellationToken ct)
    {
        var facultyId = await org.RequireDeanFacultyAsync(ct);

        var year = request.Year.Trim();
        if (!IsValidYear(year))
            throw new BadRequestException("Akademik yıl art arda iki yıl olmalı (ör. 2026-2027).", nameof(request.Year));
        if (!Enum.IsDefined(request.Season))
            throw new BadRequestException("Dönem Güz, Bahar ya da Yaz olmalı.", nameof(request.Season));
        if (await db.AcademicTerms.AnyAsync(t => t.FacultyId == facultyId && t.Year == year && t.Season == request.Season, ct))
            throw new ConflictException("Bu akademik yıl ve dönem fakültede zaten açılmış.");

        // Yeni dönem fakültenin en son not kuralları sürümüyle açılır.
        var latestRules = await rules.LatestForFacultyAsync(facultyId, ct);
        var term = new AcademicTerm { FacultyId = facultyId, Year = year, Season = request.Season, GradingRuleSetId = latestRules.Id };
        db.AcademicTerms.Add(term);
        await db.SaveChangesAsync(ct);
        return await GetAsync(term.Id, ct);
    }

    public Task<AcademicTermDto> CloseAsync(Guid id, CancellationToken ct) =>
        TransitionAsync(id, TermStatus.Open, TermStatus.Closed, "Yalnızca açık dönem kapatılabilir.", ct);

    public Task<AcademicTermDto> ReopenAsync(Guid id, CancellationToken ct) =>
        TransitionAsync(id, TermStatus.Closed, TermStatus.Open, "Yalnızca kapalı dönem yeniden açılabilir; arşiv geri alınamaz.", ct);

    public Task<AcademicTermDto> ArchiveAsync(Guid id, CancellationToken ct) =>
        TransitionAsync(id, TermStatus.Closed, TermStatus.Archived, "Önce dönem kapatılmalı; yalnızca kapalı dönem arşivlenebilir.", ct);

    /// <summary>Yalnızca hiç dersi olmayan (yanlış açılmış) dönem silinir.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var term = await LoadManageableAsync(id, ct);
        if (await db.Courses.IgnoreQueryFilters().AnyAsync(c => c.AcademicTermId == id, ct))
            throw new ConflictException("Dersi olan dönem silinemez; kapatılıp arşivlenebilir.");

        db.AcademicTerms.Remove(term);
        await db.SaveChangesAsync(ct);
    }

    private async Task<AcademicTermDto> TransitionAsync(
        Guid id, TermStatus from, TermStatus to, string error, CancellationToken ct)
    {
        var term = await LoadManageableAsync(id, ct);
        if (term.Status != from)
            throw new ConflictException(error);

        term.Status = to;
        switch (to)
        {
            case TermStatus.Closed: term.ClosedAt = DateTime.UtcNow; break;
            case TermStatus.Open: term.ClosedAt = null; break;
            case TermStatus.Archived: term.ArchivedAt = DateTime.UtcNow; break;
        }
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Başka fakültenin dönemi 404; Dekanlık değilse 403.</summary>
    private async Task<AcademicTerm> LoadManageableAsync(Guid id, CancellationToken ct)
    {
        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (term is null || term.FacultyId != (await org.MeAsync(ct)).FacultyId)
            throw new NotFoundException("Dönem bulunamadı.");
        await org.EnsureDeanOfAsync(term.FacultyId, ct, "Dönemleri yalnızca fakültenin Dekanlık Yönetimi yönetir.");
        return term;
    }

    /// <summary>"2026-2027": ikinci yıl birinciden bir fazla.</summary>
    public static bool IsValidYear(string year) =>
        year.Length == 9 && year[4] == '-'
        && int.TryParse(year[..4], out var first) && int.TryParse(year[5..], out var second)
        && first >= 2000 && second == first + 1;
}
