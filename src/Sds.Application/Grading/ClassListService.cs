using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Sınavın sınıf listesi (OBS'den alınan Excel). Birden fazla dosya eklenebilir (ör. NÖ ve İÖ şubeleri).
/// Liste değişince optik kayıtlar yeniden eşleştirilir; listede olup sınava girmeyenler devamsız sayılır.
/// </summary>
public class ClassListService(
    IAppDbContext db, ICurrentUser currentUser, ExamAccess access, ISpreadsheetReader reader,
    OpticalImportService optical, GradingService grading)
{
    public static readonly string[] StudentNoColumns =
        ["OGRENCINO", "OGRENCI NUMARASI", "OGRNO", "OGR NO", "NUMARA", "NO", "OGRENCI NO"];
    public static readonly string[] FullNameColumns = ["ADSOYAD", "ADI SOYADI", "AD SOYAD", "ADSOYADI", "ISIM SOYISIM", "OGRENCI ADI SOYADI"];
    private static readonly string[] FirstNameColumns = ["ADI", "AD", "ISIM"];
    private static readonly string[] LastNameColumns = ["SOYADI", "SOYAD", "SOYISIM"];

    public async Task<ClassListDto> GetAsync(Guid examId, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        return await LoadAsync(examId, ct);
    }

    public async Task<ClassListDto> UploadAsync(
        Guid examId, string fileName, string contentType, byte[] data, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);

        var table = SheetTable.Read(reader, fileName, data, StudentNoColumns, [.. FullNameColumns, .. FirstNameColumns]);
        var noCol = table.Column(StudentNoColumns);
        var nameCol = table.Column(FullNameColumns);
        var firstCol = nameCol is null ? table.Column(FirstNameColumns) : null;
        var lastCol = nameCol is null ? table.Column(LastNameColumns) : null;

        var warnings = new List<string>();
        var entries = new Dictionary<string, string>();
        foreach (var (row, cells) in table.DataRows())
        {
            var no = SheetTable.Cell(cells, noCol);
            var name = nameCol is not null
                ? SheetTable.Cell(cells, nameCol)
                : $"{SheetTable.Cell(cells, firstCol)} {SheetTable.Cell(cells, lastCol)}".Trim();
            if (!OpticalImportService.IsValidStudentNo(no))
            {
                warnings.Add($"Satır {row}: öğrenci numarası geçersiz ({no}), atlandı.");
                continue;
            }
            if (!entries.TryAdd(no, string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries))))
                warnings.Add($"Satır {row}: {no} numarası listede tekrar ediyor.");
        }
        if (entries.Count == 0)
            throw new BadRequestException("Dosyada geçerli öğrenci satırı bulunamadı.");

        var numbers = entries.Keys.ToList();
        var students = await db.Students.Where(s => numbers.Contains(s.StudentNo)).ToDictionaryAsync(s => s.StudentNo, ct);
        var listed = (await db.ExamStudents.Where(s => s.ExamId == examId).Select(s => s.StudentId).ToListAsync(ct)).ToHashSet();
        var added = 0;
        foreach (var (no, name) in entries)
        {
            if (!students.TryGetValue(no, out var student))
            {
                student = new Student { StudentNo = no, FullName = name.Length > 0 ? name.Truncate(200) : "(ad yok)" };
                db.Students.Add(student);
            }
            else if (name.Length > 0 && student.FullName != name)
                student.FullName = name.Truncate(200);

            if (listed.Add(student.Id))
            {
                db.ExamStudents.Add(new ExamStudent { ExamId = examId, StudentId = student.Id });
                added++;
            }
        }

        db.ExamFiles.Add(new ExamFile
        {
            ExamId = examId,
            Kind = FileKind.ClassList,
            OriginalFileName = Path.GetFileName(fileName).Truncate(255),
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType.Truncate(100),
            SizeBytes = data.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(data)),
            UploadedByUserId = currentUser.UserId ?? throw new UnauthorizedException(),
            Content = new ExamFileContent { Data = data }
        });
        await db.SaveChangesAsync(ct);
        await RefreshAsync(exam, ct);

        var result = await LoadAsync(examId, ct);
        return result with { AddedCount = added, Warnings = warnings };
    }

    /// <summary>Sınıf listesini ve dosyalarını kaldırır.</summary>
    public async Task<ClassListDto> ClearAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);
        db.ExamStudents.RemoveRange(await db.ExamStudents.Where(s => s.ExamId == examId).ToListAsync(ct));
        db.ExamFiles.RemoveRange(await db.ExamFiles.Where(f => f.ExamId == examId && f.Kind == FileKind.ClassList).ToListAsync(ct));
        // Devamsız sonuçlar yalnızca liste sayesinde vardı.
        db.ExamResults.RemoveRange(await db.ExamResults
            .Where(r => r.ExamId == examId && r.Attendance != AttendanceStatus.Present).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        await RefreshAsync(exam, ct);
        return await LoadAsync(examId, ct);
    }

    private async Task RefreshAsync(Exam exam, CancellationToken ct)
    {
        if (exam.Format == ExamFormat.MultipleChoice && await db.OpticalRecords.AnyAsync(r => r.ExamId == exam.Id, ct))
            await optical.MatchAsync(exam, ct);
        await grading.GradeAsync(exam, ct);
    }

    private async Task<ClassListDto> LoadAsync(Guid examId, CancellationToken ct)
    {
        var files = await db.ExamFiles.AsNoTracking()
            .Where(f => f.ExamId == examId && f.Kind == FileKind.ClassList)
            .OrderBy(f => f.CreatedAt)
            .Select(f => new ClassListFileDto(f.Id, f.OriginalFileName, f.SizeBytes, f.CreatedAt))
            .ToListAsync(ct);
        var matched = await db.OpticalRecords.AsNoTracking()
            .Where(r => r.ExamId == examId && r.SuggestedStudentId != null
                && (r.MatchStatus == MatchStatus.AutoMatched || r.MatchStatus == MatchStatus.ManuallyMatched))
            .Select(r => r.SuggestedStudentId!.Value)
            .ToListAsync(ct);
        var attendance = await db.ExamResults.AsNoTracking()
            .Where(r => r.ExamId == examId)
            .ToDictionaryAsync(r => r.StudentId, r => r.Attendance, ct);
        var students = await db.ExamStudents.AsNoTracking()
            .Where(s => s.ExamId == examId)
            .OrderBy(s => s.Student.StudentNo)
            .Select(s => new { s.StudentId, s.Student.StudentNo, s.Student.FullName })
            .ToListAsync(ct);

        var matchedSet = matched.ToHashSet();
        return new ClassListDto(files,
            students.Select(s => new ClassListEntryDto(s.StudentId, s.StudentNo, s.FullName,
                matchedSet.Contains(s.StudentId),
                attendance.TryGetValue(s.StudentId, out var a) ? a.ToString() : null)).ToList(),
            0, []);
    }
}
