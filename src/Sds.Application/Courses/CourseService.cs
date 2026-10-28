using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

public class CourseService(IAppDbContext db, ICurrentUser currentUser)
{
    // ---------- Okuma (kapsama tabi) ----------

    public async Task<List<CourseDto>> ListAsync(CancellationToken ct)
    {
        var visible = await VisibleCoursesAsync(ct);
        return await ToDtosAsync(visible.OrderBy(c => c.AcademicYear).ThenBy(c => c.Code), ct);
    }

    public async Task<CourseDto> GetAsync(Guid id, CancellationToken ct)
    {
        var visible = await VisibleCoursesAsync(ct);
        var dtos = await ToDtosAsync(visible.Where(c => c.Id == id), ct);
        // Görülemeyen ders ile olmayan ders aynı cevabı verir: varlığı sızdırılmaz.
        return dtos.FirstOrDefault() ?? throw new NotFoundException("Ders bulunamadı.");
    }

    // ---------- Yönetim (yalnızca Admin; controller politikasına ek olarak burada da kontrol edilir) ----------

    public async Task<CourseDto> CreateAsync(CourseRequest request, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == request.DepartmentId, ct)
            ?? throw new BadRequestException("Bölüm bulunamadı.");

        var code = request.Code.Trim().ToUpperInvariant();
        var year = request.AcademicYear.Trim();
        await EnsureUniqueAsync(code, year, request.Term, null, ct);

        var course = new Course
        {
            Code = code,
            Name = request.Name.Trim(),
            AcademicYear = year,
            Term = request.Term,
            DepartmentId = department.Id
        };
        db.Courses.Add(course);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(course.Id, ct);
    }

    public async Task<CourseDto> UpdateAsync(Guid id, CourseRequest request, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Ders bulunamadı.");
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == request.DepartmentId, ct)
            ?? throw new BadRequestException("Bölüm bulunamadı.");

        var code = request.Code.Trim().ToUpperInvariant();
        var year = request.AcademicYear.Trim();
        await EnsureUniqueAsync(code, year, request.Term, id, ct);

        course.Code = code;
        course.Name = request.Name.Trim();
        course.AcademicYear = year;
        course.Term = request.Term;
        course.DepartmentId = department.Id;
        await db.SaveChangesAsync(ct);
        return await LoadAsync(course.Id, ct);
    }

    /// <summary>Soft delete: satır durur, sorgulardan gizlenir, audit'e "Delete" yazılır.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Ders bulunamadı.");

        course.IsDeleted = true;
        course.DeletedAt = DateTime.UtcNow;
        course.DeletedByUserId = currentUser.UserId;
        await db.SaveChangesAsync(ct);
    }

    public async Task<CourseDto> AddInstructorAsync(Guid courseId, Guid userId, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        if (!await db.Courses.AnyAsync(c => c.Id == courseId, ct))
            throw new NotFoundException("Ders bulunamadı.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new BadRequestException("Kullanıcı bulunamadı.");
        if (!user.IsActive || !user.Roles.HasFlag(UserRoles.Instructor))
            throw new BadRequestException("Kullanıcı aktif bir öğretim üyesi olmalı.");

        if (await db.CourseInstructors.AnyAsync(ci => ci.CourseId == courseId && ci.UserId == userId, ct))
            throw new ConflictException("Bu öğretim üyesi derse zaten atanmış.");

        db.CourseInstructors.Add(new CourseInstructor { CourseId = courseId, UserId = userId });
        await db.SaveChangesAsync(ct);
        return await LoadAsync(courseId, ct);
    }

    public async Task<CourseDto> RemoveInstructorAsync(Guid courseId, Guid userId, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var link = await db.CourseInstructors
            .FirstOrDefaultAsync(ci => ci.CourseId == courseId && ci.UserId == userId, ct)
            ?? throw new NotFoundException("Atama bulunamadı.");

        db.CourseInstructors.Remove(link);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(courseId, ct);
    }

    // ---------- Yardımcılar ----------

    /// <summary>İsteği yapanın rolüne göre görebileceği dersler. Tüm okuma yolları buradan geçer.</summary>
    private async Task<IQueryable<Course>> VisibleCoursesAsync(CancellationToken ct)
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

    private async Task<CourseDto> LoadAsync(Guid id, CancellationToken ct) =>
        (await ToDtosAsync(db.Courses.AsNoTracking().Where(c => c.Id == id), ct)).First();

    private async Task<List<CourseDto>> ToDtosAsync(IQueryable<Course> query, CancellationToken ct)
    {
        var courses = await query
            .Select(c => new
            {
                c.Id, c.Code, c.Name, c.AcademicYear, c.Term, c.DepartmentId,
                DepartmentName = c.Department.Name,
                FacultyName = c.Department.Faculty.Name
            })
            .ToListAsync(ct);

        var ids = courses.Select(c => c.Id).ToList();
        var instructors = await db.CourseInstructors.AsNoTracking()
            .Where(ci => ids.Contains(ci.CourseId))
            .Join(db.Users, ci => ci.UserId, u => u.Id,
                (ci, u) => new { ci.CourseId, UserId = u.Id, u.FullName })
            .ToListAsync(ct);

        return courses.Select(c => new CourseDto(
            c.Id, c.Code, c.Name, c.AcademicYear, c.Term.ToString(),
            c.DepartmentId, c.DepartmentName, c.FacultyName,
            instructors.Where(i => i.CourseId == c.Id)
                .OrderBy(i => i.FullName)
                .Select(i => new CourseInstructorDto(i.UserId, i.FullName))
                .ToList())).ToList();
    }

    private async Task EnsureUniqueAsync(string code, string year, Term term, Guid? excludeId, CancellationToken ct)
    {
        // Silinmiş (soft delete) dersler de benzersizlik indeksine dahildir.
        var exists = await db.Courses.IgnoreQueryFilters().AnyAsync(
            c => c.Code == code && c.AcademicYear == year && c.Term == term && c.Id != excludeId, ct);
        if (exists)
            throw new ConflictException("Bu kod, yıl ve dönemde bir ders zaten var (silinmiş olabilir).");
    }
}
