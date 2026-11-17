using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

/// <summary>
/// Rol bazlı ders kapsamı. Ders ve sınav servisleri "kim neyi görür / kim neyi yönetir"
/// sorusunu buradan sorar; kural tek yerde durur.
/// Görme: Dekanlık fakültesinin, Bölüm Başkanlığı bölümünün, öğretim elemanı atandığı dersleri görür.
/// Ders içeriğini (sınav, soru, not) derse atanmış öğretim elemanı (sorumlu ya da yardımcı) değiştirir;
/// dersin ayarlarını (ağırlık, öğrenme çıktıları) ve yardımcı atamalarını yalnızca sorumlu öğretim elemanı;
/// dersin tanımını ve sorumlu atamasını bölümün Bölüm Başkanlığı yönetir.
/// </summary>
public class CourseScope(IAppDbContext db, ICurrentUser currentUser, OrgScope org)
{
    /// <summary>İsteği yapanın rolüne göre görebileceği dersler.</summary>
    public async Task<IQueryable<Course>> VisibleCoursesAsync(CancellationToken ct)
    {
        var query = db.Courses.AsNoTracking();
        if (currentUser.UserId is not { } userId)
            return query.Where(_ => false);

        var me = await org.MeAsync(ct);
        var isDean = org.IsDean;
        var isHead = org.IsDepartmentHead;
        var isInstructor = org.IsInstructor;
        var facultyId = me.FacultyId;
        var departmentId = me.DepartmentId;

        return query.Where(c =>
            (isDean && facultyId != null && c.Department.FacultyId == facultyId)
            || (isHead && departmentId != null && c.DepartmentId == departmentId)
            || (isInstructor && c.Instructors.Any(i => i.UserId == userId)));
    }

    /// <summary>Derse ait içerikleri (sınav, soru, sonuç) değiştirebilir mi: derse atanmış öğretim elemanı.</summary>
    public async Task<bool> CanManageAsync(Guid courseId, CancellationToken ct) =>
        (await ManageableCourseIdsAsync([courseId], ct)).Contains(courseId);

    /// <summary>Verilen derslerden isteği yapanın yönetebildikleri. Dönemi açık olmayan ders kimse için yönetilemez.</summary>
    public async Task<HashSet<Guid>> ManageableCourseIdsAsync(IReadOnlyCollection<Guid> courseIds, CancellationToken ct)
    {
        if (!org.IsInstructor || currentUser.UserId is not { } userId)
            return [];

        var ids = await db.Courses.AsNoTracking()
            .Where(c => courseIds.Contains(c.Id) && c.AcademicTerm.Status == TermStatus.Open
                        && c.Instructors.Any(ci => ci.UserId == userId))
            .Select(c => c.Id)
            .ToListAsync(ct);
        return [.. ids];
    }

    /// <summary>Dersin sorumlu öğretim elemanı mı (dönem açık olmasa da; yazmadan önce <see cref="EnsureTermOpenAsync"/>).</summary>
    public async Task<bool> IsResponsibleAsync(Guid courseId, CancellationToken ct) =>
        org.IsInstructor && currentUser.UserId is { } userId
        && await db.CourseInstructors.AnyAsync(
            ci => ci.CourseId == courseId && ci.UserId == userId && ci.Role == CourseRole.Responsible, ct);

    /// <summary>
    /// Ders ayarı ve yardımcı ataması için: görünmüyorsa 404, dönem açık değilse 409, sorumlu öğretim elemanı
    /// değilse 403 (yardımcı da 403 alır).
    /// </summary>
    public async Task EnsureResponsibleAsync(Guid courseId, CancellationToken ct, string message)
    {
        var visible = await VisibleCoursesAsync(ct);
        if (!await visible.AnyAsync(c => c.Id == courseId, ct))
            throw new NotFoundException("Ders bulunamadı.");
        await EnsureTermOpenAsync(courseId, ct);
        if (!await IsResponsibleAsync(courseId, ct))
            throw new ForbiddenException(message);
    }

    /// <summary>Dersin tanımını ve öğretim elemanı atamalarını değiştirebilir mi: dersin bölümünün Bölüm Başkanlığı.</summary>
    public async Task<bool> CanAdministerAsync(Guid courseId, CancellationToken ct)
    {
        var departmentId = await db.Courses.AsNoTracking().Where(c => c.Id == courseId)
            .Select(c => (Guid?)c.DepartmentId).FirstOrDefaultAsync(ct);
        return departmentId is { } d && await org.IsHeadOfAsync(d, ct);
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
