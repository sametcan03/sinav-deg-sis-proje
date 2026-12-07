using Sds.Application.Reports;
using Sds.Application.Grading;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

public class CourseService(IAppDbContext db, ICurrentUser currentUser, CourseScope scope, OrgScope org, Grading.GradingRulesService rules)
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

    // ---------- Yönetim: dersin bölümünün Bölüm Başkanlığı (yönerge §2) ----------

    public async Task<CourseDto> CreateAsync(CourseRequest request, CancellationToken ct)
    {
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == request.DepartmentId, ct)
            ?? throw new BadRequestException("Bölüm bulunamadı.", nameof(CourseRequest.DepartmentId));
        await org.EnsureHeadOfAsync(department.Id, ct, "Ders yalnızca kendi bölümünün Bölüm Başkanlığınca tanımlanır.");

        var code = request.Code.Trim().ToUpperInvariant();
        await EnsureOpenTermAsync(request.AcademicTermId, department.FacultyId, ct);
        await EnsureUniqueAsync(code, request.AcademicTermId, null, ct);

        var course = new Course
        {
            Code = code,
            Name = request.Name.Trim(),
            AcademicTermId = request.AcademicTermId,
            Semester = request.Semester,
            Credit = request.Credit,
            Ects = request.Ects,
            DepartmentId = department.Id
        };
        // 3.2: plan dönemin not kuralları sürümündeki varsayılandan gelir; eski API'nin vize ağırlığı verilirse vize + final.
        var plan = request.MidtermWeight is { } w ? AssessmentPlan.Legacy(w) : await DefaultPlanAsync(request.AcademicTermId, ct);
        course.AssessmentPlan = AssessmentPlan.Serialize(plan);
        course.MidtermWeight = AssessmentPlan.MidtermWeightOf(plan);
        db.Courses.Add(course);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(course.Id, ct);
    }

    public async Task<CourseDto> UpdateAsync(Guid id, CourseRequest request, CancellationToken ct)
    {
        var course = await LoadVisibleForAdministrationAsync(id, ct);
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == request.DepartmentId, ct)
            ?? throw new BadRequestException("Bölüm bulunamadı.", nameof(CourseRequest.DepartmentId));
        if (department.Id != course.DepartmentId)
            await org.EnsureHeadOfAsync(department.Id, ct, "Ders yalnızca kendi bölümünüze taşınabilir.");

        var code = request.Code.Trim().ToUpperInvariant();
        if (request.AcademicTermId != course.AcademicTermId)
            await EnsureOpenTermAsync(request.AcademicTermId, department.FacultyId, ct);
        await EnsureUniqueAsync(code, request.AcademicTermId, id, ct);

        course.Code = code;
        course.Name = request.Name.Trim();
        course.AcademicTermId = request.AcademicTermId;
        course.Semester = request.Semester;
        course.Credit = request.Credit;
        course.Ects = request.Ects;
        // Değerlendirme planı burada değişmez: planı yalnız sorumlu öğretim elemanı açık dönemde düzenler (SetAssessmentPlanAsync).
        course.DepartmentId = department.Id;
        await db.SaveChangesAsync(ct);
        return await LoadAsync(course.Id, ct);
    }

    /// <summary>Dönem notu ağırlığı (ders ayarı): yalnızca sorumlu öğretim elemanı değiştirebilir.</summary>
    public async Task<CourseDto> SetMidtermWeightAsync(Guid id, CourseWeightRequest request, CancellationToken ct)
    {
        await scope.EnsureResponsibleAsync(id, ct, "Ağırlığı yalnızca dersin sorumlu öğretim elemanı değiştirebilir.");

        var course = await db.Courses.FirstAsync(c => c.Id == id, ct);
        // Eski uç: "vize %X" → plan vize %X + final %(100−X).
        var plan = AssessmentPlan.Validate(AssessmentPlan.Legacy(request.MidtermWeight));
        course.AssessmentPlan = AssessmentPlan.Serialize(plan);
        course.MidtermWeight = AssessmentPlan.MidtermWeightOf(plan);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>
    /// Değerlendirme planı (ders ayarı): yalnızca sorumlu öğretim elemanı, açık dönemde. Ağırlıklar toplamı 100;
    /// bütünleme plana girmez (finalin yerine sayılır). Tek finalli ders: Final 100.
    /// </summary>
    public async Task<CourseDto> SetAssessmentPlanAsync(Guid id, AssessmentPlanRequest request, CancellationToken ct)
    {
        await scope.EnsureResponsibleAsync(id, ct, "Değerlendirme planını yalnızca dersin sorumlu öğretim elemanı değiştirebilir.");

        var plan = AssessmentPlan.Validate(request.Components.Select(GradingRulesService.ToComponent));
        var course = await db.Courses.FirstAsync(c => c.Id == id, ct);
        course.AssessmentPlan = AssessmentPlan.Serialize(plan);
        course.MidtermWeight = AssessmentPlan.MidtermWeightOf(plan);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(id, ct);
    }

    /// <summary>Soft delete: satır durur, sorgulardan gizlenir, audit'e "Delete" yazılır.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var course = await LoadVisibleForAdministrationAsync(id, ct);

        course.IsDeleted = true;
        course.DeletedAt = DateTime.UtcNow;
        course.DeletedByUserId = currentUser.UserId;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Derse öğretim elemanı atar: bölümün Bölüm Başkanlığı, fakültedeki aktif öğretim elemanlarından; görev
    /// sorumlu (varsayılan) ya da yardımcı olabilir.
    /// </summary>
    public async Task<CourseDto> AddInstructorAsync(Guid courseId, Guid userId, CancellationToken ct,
        CourseRole role = CourseRole.Responsible)
    {
        var course = await LoadVisibleForAdministrationAsync(courseId, ct);
        return await AssignAsync(course, userId, role, ct);
    }

    /// <summary>Sorumlu öğretim elemanı dersine yardımcı atar (yardımcı başka yardımcı atayamaz).</summary>
    public async Task<CourseDto> AddAssistantAsync(Guid courseId, Guid userId, CancellationToken ct)
    {
        await scope.EnsureResponsibleAsync(courseId, ct, "Yardımcıyı yalnızca dersin sorumlu öğretim elemanı atar.");
        var course = await db.Courses.FirstAsync(c => c.Id == courseId, ct);
        return await AssignAsync(course, userId, CourseRole.Assistant, ct);
    }

    /// <summary>Yardımcının yetkisini kaldırır: dersin sorumlu öğretim elemanı ya da bölümün Bölüm Başkanlığı.</summary>
    public async Task<CourseDto> RemoveAssistantAsync(Guid courseId, Guid userId, CancellationToken ct)
    {
        if (await scope.CanAdministerAsync(courseId, ct))
            await LoadVisibleForAdministrationAsync(courseId, ct);
        else
            await scope.EnsureResponsibleAsync(courseId, ct, "Yardımcıyı yalnızca dersin sorumlu öğretim elemanı kaldırır.");

        var link = await db.CourseInstructors
                       .FirstOrDefaultAsync(ci => ci.CourseId == courseId && ci.UserId == userId && ci.Role == CourseRole.Assistant, ct)
                   ?? throw new NotFoundException("Yardımcı ataması bulunamadı.");
        db.CourseInstructors.Remove(link);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(courseId, ct);
    }

    private async Task<CourseDto> AssignAsync(Course course, Guid userId, CourseRole role, CancellationToken ct)
    {
        if (!Enum.IsDefined(role))
            throw new BadRequestException("Görev sorumlu ya da yardımcı olmalı.", "Role");
        var courseId = course.Id;
        var courseFaculty = await org.FacultyOfDepartmentAsync(course.DepartmentId, ct);

        var user = await db.Users.Where(u => u.Id == userId)
                       .Select(u => new { u.IsActive, u.Roles, FacultyId = u.Department != null ? (Guid?)u.Department.FacultyId : null })
                       .FirstOrDefaultAsync(ct)
                   ?? throw new BadRequestException("Kullanıcı bulunamadı.");
        if (!user.IsActive || !user.Roles.HasFlag(UserRoles.Instructor))
            throw new BadRequestException("Kullanıcı aktif bir öğretim elemanı olmalı.");
        if (user.FacultyId != courseFaculty)
            throw new BadRequestException("Derse yalnızca aynı fakültedeki öğretim elemanları atanabilir.");

        if (await db.CourseInstructors.AnyAsync(ci => ci.CourseId == courseId && ci.UserId == userId, ct))
            throw new ConflictException("Bu öğretim elemanı derse zaten atanmış.");

        db.CourseInstructors.Add(new CourseInstructor { CourseId = courseId, UserId = userId, Role = role });
        await db.SaveChangesAsync(ct);
        return await LoadAsync(courseId, ct);
    }

    public async Task<CourseDto> RemoveInstructorAsync(Guid courseId, Guid userId, CancellationToken ct)
    {
        await LoadVisibleForAdministrationAsync(courseId, ct);

        var link = await db.CourseInstructors
            .FirstOrDefaultAsync(ci => ci.CourseId == courseId && ci.UserId == userId, ct)
            ?? throw new NotFoundException("Atama bulunamadı.");

        db.CourseInstructors.Remove(link);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(courseId, ct);
    }

    /// <summary>Ders formunda seçilebilecek bölümler: isteği yapanın Bölüm Başkanı olduğu bölüm.</summary>
    public async Task<List<Organization.DepartmentDto>> DefinableDepartmentsAsync(CancellationToken ct)
    {
        var me = await org.MeAsync(ct);
        if (!org.IsDepartmentHead || me.DepartmentId is not { } departmentId)
            return [];
        return await db.Departments.AsNoTracking().Where(d => d.Id == departmentId)
            .Select(d => new Organization.DepartmentDto(d.Id, d.FacultyId, d.Faculty.Name, d.Name))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Derse atanabilecek öğretim elemanları: Bölüm Başkanlığı ya da sorumlu öğretim elemanı için (yardımcı
    /// ataması); yetkisi yoksa boş liste.
    /// </summary>
    public async Task<List<InstructorCandidateDto>> AssignableInstructorsAsync(Guid courseId, CancellationToken ct)
    {
        if (!await scope.CanAdministerAsync(courseId, ct) && !await scope.IsResponsibleAsync(courseId, ct))
            return [];
        var facultyId = await db.Courses.Where(c => c.Id == courseId).Select(c => c.Department.FacultyId).FirstAsync(ct);
        return await db.Users.AsNoTracking()
            .Where(u => u.IsActive && (u.Roles & UserRoles.Instructor) != 0
                        && u.Department != null && u.Department.FacultyId == facultyId
                        && !db.CourseInstructors.Any(ci => ci.CourseId == courseId && ci.UserId == u.Id))
            .OrderBy(u => u.FullName)
            .Select(u => new InstructorCandidateDto(u.Id, u.FullName, u.Department!.Name))
            .ToListAsync(ct);
    }

    // ---------- Yardımcılar ----------

    /// <summary>Dönemin not kuralları sürümündeki varsayılan değerlendirme planı.</summary>
    public static async Task<IReadOnlyList<AssessmentComponent>> DefaultPlanAsync(IAppDbContext db, Guid termId, CancellationToken ct)
    {
        var set = await db.AcademicTerms.AsNoTracking().Where(t => t.Id == termId).Select(t => t.GradingRuleSet).FirstOrDefaultAsync(ct);
        return set is null ? AssessmentPlan.Legacy(40) : GradingPolicy.FromRuleSet(set).EffectiveDefaultPlan;
    }

    private Task<IReadOnlyList<AssessmentComponent>> DefaultPlanAsync(Guid termId, CancellationToken ct) => DefaultPlanAsync(db, termId, ct);

    /// <summary>Görünmüyorsa 404, dönem açık değilse 409, bölüm başkanı değilse 403. Dönen ders izlenir.</summary>
    private async Task<Course> LoadVisibleForAdministrationAsync(Guid id, CancellationToken ct)
    {
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct);
        var visible = await scope.VisibleCoursesAsync(ct);
        if (course is null || !await visible.AnyAsync(c => c.Id == id, ct))
            throw new NotFoundException("Ders bulunamadı.");
        await scope.EnsureTermOpenAsync(id, ct);
        await org.EnsureHeadOfAsync(course.DepartmentId, ct, "Dersi yalnızca bölümün Bölüm Başkanlığı değiştirebilir.");
        return course;
    }

    private async Task<CourseDto> LoadAsync(Guid id, CancellationToken ct) =>
        (await ToDtosAsync(db.Courses.AsNoTracking().Where(c => c.Id == id), ct)).First();

    private async Task<List<CourseDto>> ToDtosAsync(IQueryable<Course> query, CancellationToken ct)
    {
        var courses = await query
            .Select(c => new
            {
                c.Id, c.Code, c.Name, c.AcademicTermId, c.AcademicTerm.Year, c.AcademicTerm.Season, TermStatus = c.AcademicTerm.Status,
                c.DepartmentId, c.MidtermWeight, c.Semester, c.Credit, c.Ects, c.AssessmentPlan,
                DepartmentName = c.Department.Name,
                FacultyName = c.Department.Faculty.Name
            })
            .ToListAsync(ct);

        var ids = courses.Select(c => c.Id).ToList();
        var instructors = await db.CourseInstructors.AsNoTracking()
            .Where(ci => ids.Contains(ci.CourseId))
            .Join(db.Users, ci => ci.UserId, u => u.Id,
                (ci, u) => new { ci.CourseId, UserId = u.Id, u.FullName, ci.Role })
            .ToListAsync(ct);

        return courses.Select(c => new CourseDto(
            c.Id, c.Code, c.Name, c.Year, c.Season.ToString(),
            c.DepartmentId, c.DepartmentName, c.FacultyName,
            instructors.Where(i => i.CourseId == c.Id)
                .OrderBy(i => i.Role).ThenBy(i => i.FullName)
                .Select(i => new CourseInstructorDto(i.UserId, i.FullName, i.Role.ToString()))
                .ToList(),
            c.MidtermWeight, c.AcademicTermId, c.TermStatus.ToString(), c.Semester, c.Credit, c.Ects,
            AssessmentPlan.Read(c.AssessmentPlan, c.MidtermWeight).Select(p => new PlanItemDto(p.Type.ToString(), p.Weight, p.Count)).ToList())).ToList();
    }

    private async Task EnsureUniqueAsync(string code, Guid termId, Guid? excludeId, CancellationToken ct)
    {
        // Silinmiş (soft delete) dersler de benzersizlik indeksine dahildir.
        var exists = await db.Courses.IgnoreQueryFilters().AnyAsync(
            c => c.Code == code && c.AcademicTermId == termId && c.Id != excludeId, ct);
        if (exists)
            throw new ConflictException("Bu kod ve dönemde bir ders zaten var (silinmiş olabilir).");
    }

    private async Task EnsureOpenTermAsync(Guid termId, Guid facultyId, CancellationToken ct)
    {
        var term = await db.AcademicTerms.Where(t => t.Id == termId).Select(t => new { t.Status, t.FacultyId }).FirstOrDefaultAsync(ct);
        if (term is null || term.FacultyId != facultyId)
            throw new BadRequestException("Dönem bulunamadı ya da bölümün fakültesine ait değil.", nameof(CourseRequest.AcademicTermId));
        if (term.Status != TermStatus.Open)
            throw new BadRequestException("Ders yalnızca açık döneme eklenebilir.", nameof(CourseRequest.AcademicTermId));
    }
}
