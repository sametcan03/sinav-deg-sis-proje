using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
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

    /// <summary>Verilen derslerden isteği yapanın yönetebildikleri.</summary>
    public async Task<HashSet<Guid>> ManageableCourseIdsAsync(IReadOnlyCollection<Guid> courseIds, CancellationToken ct)
    {
        if (currentUser.Roles.HasFlag(UserRoles.Admin))
            return [.. courseIds];
        if (!currentUser.Roles.HasFlag(UserRoles.Instructor) || currentUser.UserId is not { } userId)
            return [];

        var ids = await db.CourseInstructors.AsNoTracking()
            .Where(ci => ci.UserId == userId && courseIds.Contains(ci.CourseId))
            .Select(ci => ci.CourseId)
            .ToListAsync(ct);
        return [.. ids];
    }
}
