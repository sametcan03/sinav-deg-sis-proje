using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Terms;

/// <summary>
/// Akademik dönemler. Dekanlık (şimdilik Admin ve Dekan) dönem açar, kapatır, yeniden açar ve arşivler.
/// Durum akışı: Açık ⇄ Kapalı → Arşiv. Arşiv geri alınmaz. Kapalı ve arşivdeki dönemin dersleri ve sınavları
/// değiştirilemez (bkz. <see cref="Courses.CourseScope.EnsureTermOpenAsync"/>).
/// </summary>
public class AcademicTermService(IAppDbContext db, ICurrentUser currentUser)
{
    public const UserRoles Managers = UserRoles.Admin | UserRoles.Dean;

    public bool CanManage => (currentUser.Roles & Managers) != 0;

    public async Task<List<AcademicTermDto>> ListAsync(CancellationToken ct) =>
        (await db.AcademicTerms.AsNoTracking()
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

    public async Task<AcademicTermDto> GetAsync(Guid id, CancellationToken ct) =>
        (await ListAsync(ct)).FirstOrDefault(t => t.Id == id) ?? throw new NotFoundException("Dönem bulunamadı.");

    public async Task<AcademicTermDto> CreateAsync(AcademicTermRequest request, CancellationToken ct)
    {
        currentUser.EnsureAnyRole(Managers);

        var year = request.Year.Trim();
        if (!IsValidYear(year))
            throw new BadRequestException("Akademik yıl art arda iki yıl olmalı (ör. 2026-2027).", nameof(request.Year));
        if (!Enum.IsDefined(request.Season))
            throw new BadRequestException("Dönem Güz, Bahar ya da Yaz olmalı.", nameof(request.Season));
        if (await db.AcademicTerms.AnyAsync(t => t.Year == year && t.Season == request.Season, ct))
            throw new ConflictException("Bu akademik yıl ve dönem zaten açılmış.");

        var term = new AcademicTerm { Year = year, Season = request.Season };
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
        currentUser.EnsureAnyRole(Managers);

        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("Dönem bulunamadı.");
        if (await db.Courses.IgnoreQueryFilters().AnyAsync(c => c.AcademicTermId == id, ct))
            throw new ConflictException("Dersi olan dönem silinemez; kapatılıp arşivlenebilir.");

        db.AcademicTerms.Remove(term);
        await db.SaveChangesAsync(ct);
    }

    private async Task<AcademicTermDto> TransitionAsync(
        Guid id, TermStatus from, TermStatus to, string error, CancellationToken ct)
    {
        currentUser.EnsureAnyRole(Managers);

        var term = await db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new NotFoundException("Dönem bulunamadı.");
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

    /// <summary>"2026-2027": ikinci yıl birinciden bir fazla.</summary>
    public static bool IsValidYear(string year) =>
        year.Length == 9 && year[4] == '-'
        && int.TryParse(year[..4], out var first) && int.TryParse(year[5..], out var second)
        && first >= 2000 && second == first + 1;
}
