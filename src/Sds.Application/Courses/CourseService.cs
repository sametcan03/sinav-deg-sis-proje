using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

public class CourseService(IAppDbContext db, ICurrentUser currentUser, CourseScope scope)
{
    // ---------- Okuma (kapsama tabi) ----------

    public async Task<List<CourseDto>> ListAsync(CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        return await ToDtosAsync(visible
            .OrderByDescending(c => c.AcademicTerm.Year).ThenByDescending(c => c.AcademicTerm.Season).ThenBy(c => c.Code), ct);
    }

    public async Task<CourseDto> GetAsync(Guid id, CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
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
        await EnsureOpenTermAsync(request.AcademicTermId, ct);
        await EnsureUniqueAsync(code, request.AcademicTermId, null, ct);

        var course = new Course
        {
            Code = code,
            Name = request.Name.Trim(),
            AcademicTermId = request.AcademicTermId,
            MidtermWeight = request.MidtermWeight,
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
        await scope.EnsureTermOpenAsync(id, ct);
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == request.DepartmentId, ct)
            ?? throw new BadRequestException("Bölüm bulunamadı.");

        var code = request.Code.Trim().ToUpperInvariant();
        if (request.AcademicTermId != course.AcademicTermId)
            await EnsureOpenTermAsync(request.AcademicTermId, ct);
        await EnsureUniqueAsync(code, request.AcademicTermId, id, ct);

        course.Code = code;
        course.Name = request.Name.Trim();
        course.AcademicTermId = request.AcademicTermId;
        course.MidtermWeight = request.MidtermWeight;
        course.DepartmentId = department.Id;
        await db.SaveChangesAsync(ct);
        return await LoadAsync(course.Id, ct);
    }

    /// <summary>Dönem notu ağırlığı: Admin ya da derse atanmış öğretim üyesi değiştirebilir.</summary>
    public async Task<CourseDto> SetMidtermWeightAsync(Guid id, CourseWeightRequest request, CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        if (!await visible.AnyAsync(c => c.Id == id, ct))
            throw new NotFoundException("Ders bulunamadı.");
        await scope.EnsureTermOpenAsync(id, ct);
        if (!await scope.CanManageAsync(id, ct))
            throw new ForbiddenException("Ağırlığı yalnızca derse atanmış öğretim üyesi değiştirebilir.");

        var course = await db.Courses.FirstAsync(c => c.Id == id, ct);
        course.MidtermWeight = request.MidtermWeight;
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>Soft delete: satır durur, sorgulardan gizlenir, audit'e "Delete" yazılır.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Ders bulunamadı.");
        await scope.EnsureTermOpenAsync(id, ct);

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
        await scope.EnsureTermOpenAsync(courseId, ct);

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
        await scope.EnsureTermOpenAsync(courseId, ct);

        var link = await db.CourseInstructors
            .FirstOrDefaultAsync(ci => ci.CourseId == courseId && ci.UserId == userId, ct)
            ?? throw new NotFoundException("Atama bulunamadı.");

        db.CourseInstructors.Remove(link);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(courseId, ct);
    }

    // ---------- Yardımcılar ----------

    private async Task<CourseDto> LoadAsync(Guid id, CancellationToken ct) =>
        (await ToDtosAsync(db.Courses.AsNoTracking().Where(c => c.Id == id), ct)).First();

    private async Task<List<CourseDto>> ToDtosAsync(IQueryable<Course> query, CancellationToken ct)
    {
        var courses = await query
            .Select(c => new
            {
                c.Id, c.Code, c.Name, c.AcademicTermId, c.AcademicTerm.Year, c.AcademicTerm.Season, TermStatus = c.AcademicTerm.Status,
                c.DepartmentId, c.MidtermWeight,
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
            c.Id, c.Code, c.Name, c.Year, c.Season.ToString(),
            c.DepartmentId, c.DepartmentName, c.FacultyName,
            instructors.Where(i => i.CourseId == c.Id)
                .OrderBy(i => i.FullName)
                .Select(i => new CourseInstructorDto(i.UserId, i.FullName))
                .ToList(),
            c.MidtermWeight, c.AcademicTermId, c.TermStatus.ToString())).ToList();
    }

    private async Task EnsureUniqueAsync(string code, Guid termId, Guid? excludeId, CancellationToken ct)
    {
        // Silinmiş (soft delete) dersler de benzersizlik indeksine dahildir.
        var exists = await db.Courses.IgnoreQueryFilters().AnyAsync(
            c => c.Code == code && c.AcademicTermId == termId && c.Id != excludeId, ct);
        if (exists)
            throw new ConflictException("Bu kod ve dönemde bir ders zaten var (silinmiş olabilir).");
    }

    private async Task EnsureOpenTermAsync(Guid termId, CancellationToken ct)
    {
        var status = await db.AcademicTerms.Where(t => t.Id == termId).Select(t => (TermStatus?)t.Status).FirstOrDefaultAsync(ct)
            ?? throw new BadRequestException("Dönem bulunamadı.", nameof(CourseRequest.AcademicTermId));
        if (status != TermStatus.Open)
            throw new BadRequestException("Ders yalnızca açık döneme eklenebilir.", nameof(CourseRequest.AcademicTermId));
    }
}
