using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Application.Recovery;

/// <param name="Kind">Course ya da Exam.</param>
public record DeletedItemDto(Guid Id, string Kind, string Title, string? CourseCode, DateTime? DeletedAt, string? DeletedBy);

/// <summary>
/// 7.5 Veri kurtarma ve işlem geri alma. Silme kalıcı değildir (soft delete); silinen ders ve sınav "Geri dönüşüm"
/// listesinden geri yüklenir: ders bölüm başkanlığınca, sınav dersi yöneten öğretim elemanı ya da bölüm başkanlığınca.
/// Girilmiş bir puan değişikliği (<see cref="Core.Entities.ScoreChange"/>) geri alınabilir; puan sonradan yeniden
/// değiştiyse geri alma reddedilir. Her işlem denetim kaydına yazılır. Kapalı dönemde geri yükleme yapılmaz.
/// Veritabanının tamamı için yedekleme: <c>scripts/yedek-al.sh</c> ve <c>scripts/yedekten-don.sh</c>.
/// </summary>
public class RecoveryService(IAppDbContext db, ICurrentUser currentUser, OrgScope org, CourseScope scope,
    ScoreGridService grid, OpenEndedScoreService openEnded)
{
    public async Task<List<DeletedItemDto>> DeletedAsync(CancellationToken ct)
    {
        var me = await org.MeAsync(ct);
        var courses = db.Courses.IgnoreQueryFilters().AsNoTracking();
        IQueryable<Core.Entities.Course> allowed = org.IsDean && me.FacultyId is { } f ? courses.Where(c => c.Department.FacultyId == f)
            : org.IsDepartmentHead && me.DepartmentId is { } d ? courses.Where(c => c.DepartmentId == d)
            : courses.Where(c => c.Instructors.Any(i => i.UserId == currentUser.UserId && i.Role == CourseRole.Responsible));

        var deletedCourses = await allowed.Where(c => c.IsDeleted)
            .Select(c => new { c.Id, c.Code, c.Name, c.DeletedAt, c.DeletedByUserId }).ToListAsync(ct);
        var deletedExams = await db.Exams.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.IsDeleted && !e.Course.IsDeleted && allowed.Any(c => c.Id == e.CourseId))
            .Select(e => new { e.Id, e.Name, e.Course.Code, e.DeletedAt, e.DeletedByUserId }).ToListAsync(ct);
        var userIds = deletedCourses.Select(c => c.DeletedByUserId).Concat(deletedExams.Select(e => e.DeletedByUserId)).ToList();
        var names = await db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        string? Who(Guid? id) => id is { } x ? names.GetValueOrDefault(x) : null;

        return deletedCourses.Select(c => new DeletedItemDto(c.Id, "Course", $"{c.Code} {c.Name}", c.Code, c.DeletedAt, Who(c.DeletedByUserId)))
            .Concat(deletedExams.Select(e => new DeletedItemDto(e.Id, "Exam", e.Name, e.Code, e.DeletedAt, Who(e.DeletedByUserId))))
            .OrderByDescending(x => x.DeletedAt).ToList();
    }

    public async Task RestoreCourseAsync(Guid id, CancellationToken ct)
    {
        var course = await db.Courses.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted, ct)
            ?? throw new NotFoundException("Silinmiş ders bulunamadı.");
        if (!await org.IsHeadOfAsync(course.DepartmentId, ct)
            && !(org.IsDean && await org.IsDeanOfAsync(await org.FacultyOfDepartmentAsync(course.DepartmentId, ct), ct)))
            throw new ForbiddenException("Dersi yalnız bölümün Bölüm Başkanlığı ya da fakültenin Dekanlığı geri yükler.");
        await EnsureTermOpenAsync(course.AcademicTermId, ct);
        if (await db.Courses.AnyAsync(c => c.Code == course.Code && c.AcademicTermId == course.AcademicTermId && c.Id != id, ct))
            throw new ConflictException($"Bu dönemde {course.Code} kodlu başka bir ders var; geri yüklenemez.");
        course.IsDeleted = false;
        course.DeletedAt = null;
        course.DeletedByUserId = null;
        await db.SaveChangesAsync(ct);
    }

    public async Task RestoreExamAsync(Guid id, CancellationToken ct)
    {
        var exam = await db.Exams.IgnoreQueryFilters().Include(e => e.Course).FirstOrDefaultAsync(e => e.Id == id && e.IsDeleted, ct)
            ?? throw new NotFoundException("Silinmiş sınav bulunamadı.");
        if (exam.Course.IsDeleted)
            throw new ConflictException("Sınavın dersi de silinmiş; önce dersi geri yükleyin.");
        if (!await scope.CanManageAsync(exam.CourseId, ct) && !await org.IsHeadOfAsync(exam.Course.DepartmentId, ct))
            throw new ForbiddenException("Sınavı yalnız dersi yöneten öğretim elemanı ya da Bölüm Başkanlığı geri yükler.");
        await EnsureTermOpenAsync(exam.Course.AcademicTermId, ct);
        exam.IsDeleted = false;
        exam.DeletedAt = null;
        exam.DeletedByUserId = null;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Bir puan değişikliğini geri alır: puan eski değerine döner, geri alma da gerekçesiyle kaydedilir.</summary>
    public async Task UndoScoreChangeAsync(Guid examId, Guid changeId, CancellationToken ct)
    {
        var change = await db.ScoreChanges.AsNoTracking().FirstOrDefaultAsync(c => c.Id == changeId && c.ExamId == examId, ct)
            ?? throw new NotFoundException("Puan değişikliği bulunamadı.");
        var reason = $"Geri alındı ({change.CreatedAt:dd.MM.yyyy HH:mm} değişikliği)";
        if (change.QuestionNumber is { } number)
        {
            var current = await grid.GetAsync(examId, ct);
            var row = current.Rows.FirstOrDefault(r => r.StudentId == change.StudentId)
                ?? throw new NotFoundException("Öğrenci sınavda yok.");
            var index = current.Questions.FindIndex(q => q.Number == number);
            if (index < 0)
                throw new ConflictException("Soru artık açık uçlu değil; geri alınamaz.");
            if (row.Scores[index] != change.NewScore)
                throw new ConflictException("Puan bu değişiklikten sonra yeniden değiştirildi; önce son değişikliği geri alın.");
            var scores = row.Scores.ToList();
            scores[index] = change.OldScore;
            await grid.SaveAsync(examId, new ScoreGridRequest
            {
                Rows = [new ScoreGridRowRequest { StudentId = change.StudentId, Scores = scores }], Reason = reason
            }, ct);
        }
        else
        {
            var result = await db.ExamResults.AsNoTracking().FirstOrDefaultAsync(r => r.ExamId == examId && r.StudentId == change.StudentId, ct);
            var now = result?.Attendance == AttendanceStatus.Present ? result.RawScore : null;
            if (now != change.NewScore)
                throw new ConflictException("Not bu değişiklikten sonra yeniden değiştirildi; önce son değişikliği geri alın.");
            await openEnded.SetScoreAsync(examId, change.StudentId, new OpenEndedScoreRequest { RawScore = change.OldScore, Reason = reason }, ct);
        }
    }

    private async Task EnsureTermOpenAsync(Guid termId, CancellationToken ct)
    {
        if (await db.AcademicTerms.Where(t => t.Id == termId).Select(t => t.Status).FirstAsync(ct) != TermStatus.Open)
            throw new ConflictException("Kapalı ya da arşivlenmiş dönemde geri yükleme yapılamaz.");
    }
}
