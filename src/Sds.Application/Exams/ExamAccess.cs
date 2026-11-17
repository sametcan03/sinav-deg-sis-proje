using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Entities;

namespace Sds.Application.Exams;

/// <summary>
/// Sınava erişim kuralı: sınav, dersi görülebiliyorsa görülür; yalnızca derse atanmış
/// öğretim elemanı değiştirebilir. Sınava bağlı tüm servisler (anahtar, optik, sonuç, rapor) buradan geçer.
/// </summary>
public class ExamAccess(IAppDbContext db, CourseScope scope, OrgScope org)
{
    public async Task<IQueryable<Exam>> VisibleExamsAsync(CancellationToken ct)
    {
        var visibleCourses = await scope.VisibleCoursesAsync(ct);
        return db.Exams.AsNoTracking().Where(e => visibleCourses.Any(c => c.Id == e.CourseId));
    }

    /// <summary>Görünmüyorsa 404. Dönen sınav izlenmez (salt okuma).</summary>
    public async Task<Exam> GetVisibleAsync(Guid id, CancellationToken ct)
    {
        var exams = await VisibleExamsAsync(ct);
        return await exams.FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException("Sınav bulunamadı.");
    }

    /// <summary>Görünür değilse 404, görünür ama yönetilemiyorsa 403. Dönen sınav izlenir.</summary>
    public async Task<Exam> GetManageableAsync(Guid id, CancellationToken ct)
    {
        // Kapsam sorgusu AsNoTracking; aynı sorguya katılırsa sınav da izlenmez ve değişiklikler kaydedilmez.
        // Bu yüzden sınav ayrı (izlenen) sorguyla yüklenir, görünürlük ayrıca kontrol edilir.
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == id, ct);
        var visibleCourses = await scope.VisibleCoursesAsync(ct);
        if (exam is null || !await visibleCourses.AnyAsync(c => c.Id == exam.CourseId, ct))
            throw new NotFoundException("Sınav bulunamadı.");

        await scope.EnsureTermOpenAsync(exam.CourseId, ct);
        if (!await scope.CanManageAsync(exam.CourseId, ct))
            throw new ForbiddenException("Bu sınavı yalnızca derse atanmış öğretim elemanı değiştirebilir.");
        return exam;
    }

    /// <summary>Dekanlık işlemleri (kilit açma, arşiv) için: görünür değilse 404, dönem açık değilse 409, fakültenin Dekanlığı değilse 403.</summary>
    public async Task<Exam> GetForDeanAsync(Guid id, CancellationToken ct)
    {
        var exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == id, ct);
        var visibleCourses = await scope.VisibleCoursesAsync(ct);
        if (exam is null || !await visibleCourses.AnyAsync(c => c.Id == exam.CourseId, ct))
            throw new NotFoundException("Sınav bulunamadı.");

        await scope.EnsureTermOpenAsync(exam.CourseId, ct);
        var facultyId = await db.Courses.Where(c => c.Id == exam.CourseId).Select(c => c.Department.FacultyId).FirstAsync(ct);
        await org.EnsureDeanOfAsync(facultyId, ct, "Sınavın kilidini açma ve arşivleme fakültenin Dekanlık Yönetimindedir.");
        return exam;
    }
}
