using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.OpticalTemplates;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>
/// Optik okuyucu dosyasını içe aktarır: satırları şablona göre ayırır, öğrenci numarasına göre eşleştirir
/// (kayıtlı değilse öğrenciyi oluşturur) ve puanlar. Yeni dosya öncekinin yerini alır.
/// </summary>
public class OpticalImportService(IAppDbContext db, ICurrentUser currentUser, ExamAccess access, GradingService grading)
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    private const int MaxRows = 5000;
    private const int MaxWarnings = 50;
    private const int StudentNoMaxLength = 20;

    static OpticalImportService() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public async Task<OpticalImportResultDto> ImportAsync(
        Guid examId, string fileName, string contentType, byte[] data, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        if (exam.Format != ExamFormat.MultipleChoice)
            throw new BadRequestException("Optik veri yalnızca çoktan seçmeli sınavlara yüklenir.");
        if (exam.Status != ExamStatus.Completed)
            throw new ConflictException("Optik veri yüklemek için sınav tamamlanmış (kilitlenmemiş) olmalı.");
        if (exam.OpticalTemplateId is not { } templateId)
            throw new BadRequestException("Sınava önce bir optik şablon seçilmeli.");
        if (data.Length == 0)
            throw new BadRequestException("Dosya boş.");
        if (data.Length > MaxFileBytes)
            throw new BadRequestException($"Dosya en fazla {MaxFileBytes / 1024 / 1024} MB olabilir.");

        var template = await db.OpticalTemplates.AsNoTracking().FirstAsync(t => t.Id == templateId, ct);
        var lines = Decode(data, template.Encoding)
            .Split('\n')
            .Select((text, i) => (Text: text.TrimEnd('\r'), Row: i + 1))
            .Where(l => l.Text.Trim().Length > 0)
            .ToList();
        if (lines.Count == 0)
            throw new BadRequestException("Dosyada okunacak satır yok.");
        if (lines.Count > MaxRows)
            throw new BadRequestException($"Dosya en fazla {MaxRows} satır içerebilir.");

        // Önceki optik dosya (kayıtlarıyla birlikte) kaldırılır; sonuçlar yeniden puanlamada güncellenir.
        var previous = await db.ExamFiles.Where(f => f.ExamId == examId && f.Kind == FileKind.OpticalData).ToListAsync(ct);
        if (previous.Count > 0)
        {
            db.ExamFiles.RemoveRange(previous);
            await db.SaveChangesAsync(ct);
        }

        var file = new ExamFile
        {
            ExamId = examId,
            Kind = FileKind.OpticalData,
            OriginalFileName = Path.GetFileName(fileName).Truncate(255),
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "text/plain" : contentType.Truncate(100),
            SizeBytes = data.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(data)),
            Encoding = template.Encoding ?? "UTF-8",
            UploadedByUserId = currentUser.UserId ?? throw new UnauthorizedException(),
            Content = new ExamFileContent { Data = data }
        };
        db.ExamFiles.Add(file);

        var warnings = new List<string>();
        var parsed = lines.Select(l => (l.Row, Line: OpticalLineParser.Parse(template, l.Text, exam.QuestionCount))).ToList();
        foreach (var (row, line) in parsed)
            warnings.AddRange(line.Warnings.Select(w => $"Satır {row}: {w}"));

        var numbers = parsed.Select(p => p.Line.StudentNo).Where(IsValidStudentNo).Distinct().ToList();
        var students = await db.Students.Where(s => numbers.Contains(s.StudentNo)).ToDictionaryAsync(s => s.StudentNo, ct);

        int matched = 0, created = 0, duplicates = 0, unmatched = 0;
        var seen = new HashSet<string>();
        foreach (var (row, line) in parsed)
        {
            var record = new OpticalRecord
            {
                ExamId = examId,
                ExamFileId = file.Id,
                RowNumber = row,
                RawStudentNo = line.StudentNo.Truncate(50),
                RawFullName = line.FullName.Truncate(200),
                Booklet = line.Booklet?.Truncate(5),
                RawAnswers = line.Answers
            };
            db.OpticalRecords.Add(record);

            if (!IsValidStudentNo(line.StudentNo))
            {
                record.MatchStatus = MatchStatus.Unmatched;
                record.Note = "Öğrenci numarası okunamadı; elle eşleştirilmeli.";
                unmatched++;
                continue;
            }
            if (!seen.Add(line.StudentNo))
            {
                record.MatchStatus = MatchStatus.Duplicate;
                record.Note = "Bu öğrenci numarası dosyada daha önce geçiyor; ilk satır kullanıldı.";
                duplicates++;
                warnings.Add($"Satır {row}: {line.StudentNo} numarası tekrar ediyor.");
                continue;
            }

            if (!students.TryGetValue(line.StudentNo, out var student))
            {
                student = new Student
                {
                    StudentNo = line.StudentNo,
                    FullName = line.FullName.Length > 0 ? line.FullName.Truncate(200) : "(ad okunamadı)"
                };
                db.Students.Add(student);
                students[line.StudentNo] = student;
                record.Note = "Yeni öğrenci kaydı oluşturuldu.";
                created++;
            }
            record.MatchStatus = MatchStatus.AutoMatched;
            record.SuggestedStudentId = student.Id;
            matched++;
        }

        await db.SaveChangesAsync(ct);
        var summary = await grading.GradeAsync(exam, ct);
        warnings.AddRange(summary.Warnings);

        return new OpticalImportResultDto(file.Id, file.OriginalFileName, parsed.Count, matched, created,
            duplicates, unmatched, summary.GradedCount,
            warnings.Count > MaxWarnings
                ? [.. warnings.Take(MaxWarnings), $"... ve {warnings.Count - MaxWarnings} uyarı daha."]
                : warnings);
    }

    public static bool IsValidStudentNo(string value) =>
        value.Length is > 0 and <= StudentNoMaxLength && value.All(char.IsLetterOrDigit);

    private static string Decode(byte[] data, string? encodingName)
    {
        var encoding = Encoding.GetEncoding(encodingName ?? "UTF-8");
        using var reader = new StreamReader(new MemoryStream(data), encoding, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}

internal static class StringExtensions
{
    public static string Truncate(this string value, int max) => value.Length <= max ? value : value[..max];
}
