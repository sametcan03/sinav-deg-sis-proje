using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

/// <summary>
/// Rol bazlı ders kapsamı. Ders ve sınav servisleri "kim neyi görür / kim neyi yönetir"
/// sorusunu buradan sorar; kural tek yerde durur.
/// </summary>
public class CourseScope(IAppDbContext db, ICurrentUser currentUser)
{
    /// <summary>İsteği yapanın rolüne göre görebileceği dersler.</summary>
    public async Task<IQueryable<Course>> VisibleCoursesAsync(CancellationToken ct)
    {
        var query = db.Courses.AsNoTracking();
        var roles = currentUser.Roles;

        if (roles.HasFlag(UserRoles.Admin) || roles.HasFlag(UserRoles.Rector))
            return query;
        if (currentUser.UserId is not { } userId)
            return query.Where(_ => false);

        var me = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.DepartmentId,
                FacultyId = u.Department != null ? (Guid?)u.Department.FacultyId : null
            })
            .FirstOrDefaultAsync(ct);
        if (me is null)
            return query.Where(_ => false);

        var isDean = roles.HasFlag(UserRoles.Dean);
        var isHead = roles.HasFlag(UserRoles.DepartmentHead);
        var isInstructor = roles.HasFlag(UserRoles.Instructor);
        var facultyId = me.FacultyId;
        var departmentId = me.DepartmentId;

        return query.Where(c =>
            (isDean && facultyId != null && c.Department.FacultyId == facultyId)
            || (isHead && departmentId != null && c.DepartmentId == departmentId)
            || (isInstructor && c.Instructors.Any(i => i.UserId == userId)));
    }

    /// <summary>Derse ait içerikleri (sınav, soru, sonuç) değiştirebilir mi: Admin ya da derse atanmış öğretim üyesi.</summary>
    public async Task<bool> CanManageAsync(Guid courseId, CancellationToken ct) =>
        (await ManageableCourseIdsAsync([courseId], ct)).Contains(courseId);

    /// <summary>Verilen derslerden isteği yapanın yönetebildikleri. Dönemi açık olmayan ders kimse için yönetilemez.</summary>
    public async Task<HashSet<Guid>> ManageableCourseIdsAsync(IReadOnlyCollection<Guid> courseIds, CancellationToken ct)
    {
        var open = db.Courses.AsNoTracking()
            .Where(c => courseIds.Contains(c.Id) && c.AcademicTerm.Status == TermStatus.Open);

        if (currentUser.Roles.HasFlag(UserRoles.Admin))
            return [.. await open.Select(c => c.Id).ToListAsync(ct)];
        if (!currentUser.Roles.HasFlag(UserRoles.Instructor) || currentUser.UserId is not { } userId)
            return [];

        var ids = await open
            .Where(c => c.Instructors.Any(ci => ci.UserId == userId))
            .Select(c => c.Id)
            .ToListAsync(ct);
        return [.. ids];
    }

    /// <summary>
    /// Kapalı ya da arşivdeki dönemin dersinde hiçbir veri değiştirilemez (409). Yazan her servis, yetki
    /// kontrolünden önce bunu çağırır; böylece kullanıcı "yetkiniz yok" yerine asıl nedeni görür.
    /// </summary>
    public async Task EnsureTermOpenAsync(Guid courseId, CancellationToken ct)
    {
        var term = await db.Courses.AsNoTracking().IgnoreQueryFilters()
            .Where(c => c.Id == courseId)
            .Select(c => new { c.AcademicTerm.Year, c.AcademicTerm.Season, c.AcademicTerm.Status })
            .FirstOrDefaultAsync(ct);
        if (term is null || term.Status == TermStatus.Open)
            return;
        throw new ConflictException(term.Status == TermStatus.Archived
            ? $"{term.Year} {SeasonName(term.Season)} dönemi arşivlendi; bu dersin verileri değiştirilemez."
            : $"{term.Year} {SeasonName(term.Season)} dönemi kapalı; değişiklik için Dekanlığın dönemi yeniden açması gerekir.");
    }

    public static string SeasonName(Term season) => season switch
    {
        Term.Fall => "Güz",
        Term.Spring => "Bahar",
        Term.Summer => "Yaz",
        _ => season.ToString()
    };
}
