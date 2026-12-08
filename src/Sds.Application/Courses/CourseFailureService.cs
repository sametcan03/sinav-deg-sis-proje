using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

public record CourseFailureDto(Guid Id, Guid StudentId, string StudentNo, string FullName, string Kind, string KindText,
    string? Note, string Source, DateTime CreatedAt);

public class CourseFailureRequest
{
    [Required, StringLength(20)]
    public string StudentNo { get; init; } = string.Empty;

    /// <summary>Attendance (devamsızlık) ya da MissingSignature (imza kağıdında eksik).</summary>
    public CourseFailKind Kind { get; init; } = CourseFailKind.Attendance;

    [StringLength(500)]
    public string? Note { get; init; }
}

/// <summary>Devamsızlık sisteminden toplu aktarım: aynı öğrenci varsa türü ve açıklaması güncellenir.</summary>
public class CourseFailureImportRequest
{
    [Required, MinLength(1), MaxLength(2000)]
    public List<CourseFailureRequest> Items { get; init; } = [];

    /// <summary>Kaynak sistemin adı (ör. "Devamsızlık API").</summary>
    [StringLength(50)]
    public string? Source { get; init; }
}

public record CourseFailureImportResultDto(int Marked, List<string> NotFound);

/// <summary>
/// Dersten devamsızlık ya da imza eksikliği nedeniyle kalma işaretleri. İşaretli öğrencinin dönem harfi en düşük harftir
/// (<see cref="Reports.TermReportService"/>). Okuma dersi görebilen herkese; işaretleme dersin sorumlu öğretim elemanına
/// (dönemi açıkken). Öğrenci dersin bir sınavında (sınıf listesinde ya da sonuçlarda) bulunmalıdır.
/// </summary>
public class CourseFailureService(IAppDbContext db, CourseScope scope, ICurrentUser currentUser, IAuditLogWriter? audit = null)
{
    public static string KindText(CourseFailKind kind) => kind switch
    {
        CourseFailKind.Attendance => "Devamsızlıktan kaldı",
        CourseFailKind.MissingSignature => "İmza kağıdında eksik",
        _ => kind.ToString()
    };

    public async Task<List<CourseFailureDto>> ListAsync(Guid courseId, CancellationToken ct)
    {
        var visible = await scope.VisibleCoursesAsync(ct);
        if (!await visible.AnyAsync(c => c.Id == courseId, ct))
            throw new NotFoundException("Ders bulunamadı.");
        return await ListForAsync(courseId, ct);
    }

    /// <summary>Yetki denetimi çağırana aittir (dönem raporu kendi kapsamıyla çağırır).</summary>
    internal async Task<List<CourseFailureDto>> ListForAsync(Guid courseId, CancellationToken ct) =>
        (await db.CourseStudentFailures.AsNoTracking()
            .Where(f => f.CourseId == courseId)
            .OrderBy(f => f.Student.StudentNo)
            .Select(f => new { f.Id, f.StudentId, f.Student.StudentNo, f.Student.FullName, f.Kind, f.Note, f.Source, f.CreatedAt })
            .ToListAsync(ct))
        .Select(f => new CourseFailureDto(f.Id, f.StudentId, f.StudentNo, f.FullName, f.Kind.ToString(), KindText(f.Kind),
            f.Note, f.Source, f.CreatedAt))
        .ToList();

    public async Task<CourseFailureDto> MarkAsync(Guid courseId, CourseFailureRequest request, CancellationToken ct)
    {
        await EnsureCanEditAsync(courseId, ct);
        var result = await UpsertAsync(courseId, request, "Elle", ct)
            ?? throw new BadRequestException($"{request.StudentNo.Trim()} numaralı öğrenci bu dersin sınavlarında yok.", nameof(request.StudentNo));
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(courseId, $"{result.Student.StudentNo} işaretlendi: {KindText(result.Kind)}.", ct);
        return (await ListForAsync(courseId, ct)).First(f => f.Id == result.Id);
    }

    /// <summary>Toplu işaretleme: devamsızlık sisteminin (API) ya da yapıştırılan numara listesinin girişi.</summary>
    public async Task<CourseFailureImportResultDto> ImportAsync(Guid courseId, CourseFailureImportRequest request, CancellationToken ct)
    {
        await EnsureCanEditAsync(courseId, ct);
        var source = request.Source?.Trim() is { Length: > 0 } s ? s : "Elle";
        var notFound = new List<string>();
        var marked = 0;
        foreach (var item in request.Items.Where(i => !string.IsNullOrWhiteSpace(i.StudentNo)))
        {
            if (await UpsertAsync(courseId, item, source, ct) is null)
                notFound.Add(item.StudentNo.Trim());
            else
                marked++;
        }
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(courseId, $"{marked} öğrenci toplu işaretlendi (kaynak: {source}).", ct);
        return new CourseFailureImportResultDto(marked, notFound);
    }

    public async Task RemoveAsync(Guid courseId, Guid id, CancellationToken ct)
    {
        await EnsureCanEditAsync(courseId, ct);
        var item = await db.CourseStudentFailures.Include(f => f.Student).FirstOrDefaultAsync(f => f.Id == id && f.CourseId == courseId, ct)
            ?? throw new NotFoundException("İşaret bulunamadı.");
        db.CourseStudentFailures.Remove(item);
        await db.SaveChangesAsync(ct);
        await WriteAuditAsync(courseId, $"{item.Student.StudentNo} için kalma işareti kaldırıldı.", ct);
    }

    private async Task<CourseStudentFailure?> UpsertAsync(Guid courseId, CourseFailureRequest request, string source, CancellationToken ct)
    {
        var no = request.StudentNo.Trim();
        // Öğrenci dersin herhangi bir sınavının sınıf listesinde ya da sonuçlarında olmalı.
        var student = await db.Students
            .Where(s => s.StudentNo == no
                        && (db.ExamStudents.Any(x => x.StudentId == s.Id && x.Exam.CourseId == courseId)
                            || db.ExamResults.Any(x => x.StudentId == s.Id && x.Exam.CourseId == courseId)))
            .FirstOrDefaultAsync(ct);
        if (student is null)
            return null;
        if (!Enum.IsDefined(request.Kind))
            throw new BadRequestException("Kalma türü geçersiz.", nameof(request.Kind));

        var item = db.CourseStudentFailures.Local.FirstOrDefault(f => f.CourseId == courseId && f.StudentId == student.Id)
                   ?? await db.CourseStudentFailures.FirstOrDefaultAsync(f => f.CourseId == courseId && f.StudentId == student.Id, ct);
        if (item is null)
        {
            item = new CourseStudentFailure { CourseId = courseId, StudentId = student.Id };
            db.CourseStudentFailures.Add(item);
        }
        else
            item.UpdatedAt = DateTime.UtcNow;
        item.Student = student;
        item.Kind = request.Kind;
        item.Note = request.Note?.Trim() is { Length: > 0 } n ? n : null;
        item.Source = source.Truncate(50);
        item.MarkedByUserId = currentUser.UserId;
        return item;
    }

    private async Task EnsureCanEditAsync(Guid courseId, CancellationToken ct)
    {
        await scope.EnsureResponsibleAsync(courseId, ct, "Devamsızlık işaretini yalnızca dersin sorumlu öğretim elemanı yapar.");
    }

    private Task WriteAuditAsync(Guid courseId, string summary, CancellationToken ct) => audit is null
        ? Task.CompletedTask
        : audit.WriteAsync(new AuditEntry(currentUser.UserId, currentUser.Email ?? "system", AuditActions.Update, nameof(CourseStudentFailure),
            courseId, "Devamsızlık/imza: " + summary, currentUser.IpAddress), ct);
}
