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
/// Optik okuyucu dosyasını içe aktarır: satırları şablona göre ayırır, öğrencilerle eşleştirir ve puanlar.
/// Sınıf listesi yüklüyse yalnızca listedeki öğrencilerle eşleşir (listede olmayan numara için benzer öğrenci
/// önerilir); liste yoksa numarası kayıtlı olmayan öğrenci oluşturulur. Yeni dosya öncekinin yerini alır.
/// </summary>
public class OpticalImportService(IAppDbContext db, ICurrentUser currentUser, ExamAccess access, GradingService grading)
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    private const int MaxRows = 5000;
    private const int MaxWarnings = 50;
    private const int MaxQuestions = 200;
    private const int StudentNoMaxLength = 20;

    static OpticalImportService() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public async Task<OpticalImportResultDto> ImportAsync(
        Guid examId, string fileName, string contentType, byte[] data, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        if (!ExamRules.HasOptical(exam))
            throw new BadRequestException("Optik veri yalnızca çoktan seçmeli ve karma sınavlara yüklenir.");
        ExamRules.EnsureGradable(exam);
        if (exam.OpticalTemplateId is not { } templateId)
            throw new BadRequestException("Sınava önce bir optik şablon seçilmeli.");

        var template = await db.OpticalTemplates.AsNoTracking().FirstAsync(t => t.Id == templateId, ct);
        var lines = ReadLines(template, data);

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
        foreach (var (row, text) in lines)
        {
            var line = OpticalLineParser.Parse(template, text, ExamRules.McCount(exam));
            warnings.AddRange(line.Warnings.Select(w => $"Satır {row}: {w}"));
            db.OpticalRecords.Add(new OpticalRecord
            {
                ExamId = examId,
                ExamFileId = file.Id,
                RowNumber = row,
                RawStudentNo = line.StudentNo.Truncate(50),
                RawFullName = line.FullName.Truncate(200),
                Booklet = line.Booklet?.Truncate(5),
                RawAnswers = line.Answers
            });
        }
        await StampTemplateVersionAsync(exam, templateId, ct);
        await db.SaveChangesAsync(ct);

        var match = await MatchAsync(exam, ct);
        warnings.AddRange(match.Warnings);
        var summary = await grading.GradeAsync(exam, ct);
        warnings.AddRange(summary.Warnings);

        return new OpticalImportResultDto(file.Id, file.OriginalFileName, lines.Count, match.Matched, match.Created,
            match.Duplicates, match.Unmatched, summary.GradedCount,
            warnings.Count > MaxWarnings
                ? [.. warnings.Take(MaxWarnings), $"... ve {warnings.Count - MaxWarnings} uyarı daha."]
                : warnings,
            match.Suggested);
    }

    /// <summary>Optik dosyayı ve kayıtlarını kaldırır; sonuçlar yeniden hesaplanır (listedekiler devamsız kalır).</summary>
    public async Task RemoveAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        ExamRules.EnsureGradable(exam);
        db.ExamFiles.RemoveRange(await db.ExamFiles.Where(f => f.ExamId == examId && f.Kind == FileKind.OpticalData).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        await grading.GradeAsync(exam, ct);
    }

    public record MatchSummary(int Matched, int Created, int Duplicates, int Unmatched, int Suggested, List<string> Warnings);

    /// <summary>
    /// Elle eşleştirilmemiş ve çıkarılmamış kayıtları yeniden eşleştirir (sınıf listesi değiştiğinde de çağrılır).
    /// Puanlamaz; ardından <see cref="GradingService.GradeAsync"/> çağrılmalı.
    /// </summary>
    public async Task<MatchSummary> MatchAsync(Exam exam, CancellationToken ct)
    {
        var records = await db.OpticalRecords.Where(r => r.ExamId == exam.Id).OrderBy(r => r.RowNumber).ToListAsync(ct);
        var roster = await db.ExamStudents.AsNoTracking()
            .Where(s => s.ExamId == exam.Id)
            .Select(s => new StudentMatcher.Candidate(s.StudentId, s.Student.StudentNo, s.Student.FullName))
            .ToListAsync(ct);
        var useRoster = roster.Count > 0;
        var rosterByNo = roster.ToDictionary(s => s.StudentNo);

        var taken = records
            .Where(r => r.MatchStatus == MatchStatus.ManuallyMatched && r.SuggestedStudentId is not null)
            .Select(r => r.SuggestedStudentId!.Value)
            .ToHashSet();

        var pending = records.Where(r => r.MatchStatus is not (MatchStatus.ManuallyMatched or MatchStatus.Ignored)).ToList();
        var numbers = pending.Select(r => r.RawStudentNo.Trim()).Where(IsValidStudentNo).Distinct().ToList();
        var students = useRoster
            ? new Dictionary<string, Student>()
            : await db.Students.Where(s => numbers.Contains(s.StudentNo)).ToDictionaryAsync(s => s.StudentNo, ct);

        int matched = 0, created = 0, duplicates = 0, unmatched = 0, suggested = 0;
        var warnings = new List<string>();
        var seen = new HashSet<string>();
        foreach (var record in pending)
        {
            record.SuggestedStudentId = null;
            record.MatchScore = null;
            record.Note = null;
            var no = record.RawStudentNo.Trim();

            if (!IsValidStudentNo(no))
            {
                record.MatchStatus = MatchStatus.Unmatched;
                record.Note = "Öğrenci numarası okunamadı; elle eşleştirilmeli.";
                unmatched++;
            }
            else if (!seen.Add(no))
            {
                record.MatchStatus = MatchStatus.Duplicate;
                record.Note = "Bu öğrenci numarası dosyada daha önce geçiyor; ilk satır kullanıldı.";
                duplicates++;
                warnings.Add($"Satır {record.RowNumber}: {no} numarası tekrar ediyor.");
            }
            else if (useRoster)
            {
                if (rosterByNo.TryGetValue(no, out var listed) && taken.Add(listed.StudentId))
                {
                    record.MatchStatus = MatchStatus.AutoMatched;
                    record.SuggestedStudentId = listed.StudentId;
                    matched++;
                }
                else
                {
                    record.MatchStatus = MatchStatus.Unmatched;
                    record.Note = "Numara sınıf listesinde yok.";
                    unmatched++;
                }
            }
            else
            {
                if (!students.TryGetValue(no, out var student))
                {
                    student = new Student
                    {
                        StudentNo = no,
                        FullName = record.RawFullName.Length > 0 ? record.RawFullName : "(ad okunamadı)"
                    };
                    db.Students.Add(student);
                    students[no] = student;
                    record.Note = "Yeni öğrenci kaydı oluşturuldu.";
                    created++;
                }
                if (taken.Add(student.Id))
                {
                    record.MatchStatus = MatchStatus.AutoMatched;
                    record.SuggestedStudentId = student.Id;
                    matched++;
                }
                else
                {
                    record.MatchStatus = MatchStatus.Duplicate;
                    record.Note = "Bu öğrenci başka bir satırla elle eşleştirilmiş.";
                    duplicates++;
                }
            }
        }

        // Sınıf listesinde bulunamayan satırlar için numarası ya da adı benzeyen, henüz eşleşmemiş öğrenci önerilir.
        if (useRoster)
        {
            var free = roster.Where(s => !taken.Contains(s.StudentId)).ToList();
            foreach (var record in pending.Where(r => r.MatchStatus == MatchStatus.Unmatched))
            {
                if (StudentMatcher.Suggest(record.RawStudentNo.Trim(), record.RawFullName, free) is not { } hit)
                    continue;
                record.MatchStatus = MatchStatus.SuggestedMatch;
                record.SuggestedStudentId = hit.Student.StudentId;
                record.MatchScore = Math.Round(hit.Score, 2);
                record.Note = $"Öneri: {hit.Student.StudentNo} {hit.Student.FullName}";
                unmatched--;
                suggested++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new MatchSummary(matched, created, duplicates, unmatched, suggested, warnings);
    }

    /// <summary>Soru sayısı değiştiğinde saklanan dosyadan cevapları yeniden okur (eşleştirmeler korunur).</summary>
    public async Task ReparseAsync(Exam exam, CancellationToken ct)
    {
        if (exam.OpticalTemplateId is not { } templateId)
            return;
        var file = await db.ExamFiles.AsNoTracking()
            .Where(f => f.ExamId == exam.Id && f.Kind == FileKind.OpticalData)
            .Select(f => new { f.Id, f.Content!.Data })
            .FirstOrDefaultAsync(ct);
        if (file is null)
            return;

        var template = await db.OpticalTemplates.AsNoTracking().FirstAsync(t => t.Id == templateId, ct);
        var lines = ReadLines(template, file.Data).ToDictionary(l => l.Row, l => l.Text);
        var records = await db.OpticalRecords.Where(r => r.ExamFileId == file.Id).ToListAsync(ct);
        foreach (var record in records)
            if (lines.TryGetValue(record.RowNumber, out var text))
                record.RawAnswers = OpticalLineParser.Parse(template, text, ExamRules.McCount(exam)).Answers;
        await StampTemplateVersionAsync(exam, templateId, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>3.5 Optik verinin hangi şablon sürümüyle okunduğu sınava yazılır.</summary>
    private async Task StampTemplateVersionAsync(Exam exam, Guid templateId, CancellationToken ct)
    {
        var version = (await Versioning.LatestAsync(db, Versioning.OpticalTemplate, templateId, ct)).GetValueOrDefault("");
        var tracked = await db.Exams.IgnoreQueryFilters().FirstAsync(e => e.Id == exam.Id, ct);
        tracked.OpticalTemplateVersion = version == 0 ? null : version;
        exam.OpticalTemplateVersion = tracked.OpticalTemplateVersion;
    }

    /// <summary>
    /// Dosyadaki işaretli en son cevap konumu: sınav oluşturulurken soru sayısı tahmini için.
    /// Hiç işaret yoksa null.
    /// </summary>
    public static int? InferQuestionCount(OpticalTemplate template, byte[] data)
    {
        var last = 0;
        foreach (var (_, text) in ReadLines(template, data))
        {
            var answers = OpticalLineParser.Parse(template, text, MaxQuestions).Answers;
            var index = answers.TrimEnd(OpticalLineParser.BlankSymbol).Length;
            last = Math.Max(last, index);
        }
        return last == 0 ? null : last;
    }

    /// <summary>Yüklü optik dosyanın bilgisi; yoksa null.</summary>
    public async Task<ClassListFileDto?> GetFileAsync(Guid examId, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        return await db.ExamFiles.AsNoTracking()
            .Where(f => f.ExamId == examId && f.Kind == FileKind.OpticalData)
            .Select(f => new ClassListFileDto(f.Id, f.OriginalFileName, f.SizeBytes, f.CreatedAt))
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Dosyaya bakarak sınav ayarlarını tahmin eder: işaretli en son cevap konumu (soru sayısı) ve
    /// satırlarda geçen en büyük kitapçık harfi (kitapçık sayısı).
    /// </summary>
    public async Task<(int? QuestionCount, int BookletCount)> InspectAsync(Guid templateId, byte[] data, CancellationToken ct)
    {
        var template = await db.OpticalTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == templateId, ct)
            ?? throw new BadRequestException("Optik şablon bulunamadı.", "OpticalTemplateId");
        var booklets = ReadLines(template, data)
            .Select(l => OpticalLineParser.Parse(template, l.Text, 1).Booklet)
            .Where(b => b is { Length: 1 } && b[0] is >= 'A' and <= 'F')
            .Select(b => b![0] - 'A' + 1)
            .DefaultIfEmpty(1)
            .Max();
        return (InferQuestionCount(template, data), booklets);
    }

    public static bool IsValidStudentNo(string value) =>
        value.Length is > 0 and <= StudentNoMaxLength && value.All(char.IsLetterOrDigit);

    private static List<(int Row, string Text)> ReadLines(OpticalTemplate template, byte[] data)
    {
        if (data.Length == 0)
            throw new BadRequestException("Dosya boş.");
        if (data.Length > MaxFileBytes)
            throw new BadRequestException($"Dosya en fazla {MaxFileBytes / 1024 / 1024} MB olabilir.");

        var lines = Decode(data, template.Encoding)
            .Split('\n')
            .Select((text, i) => (Row: i + 1, Text: text.TrimEnd('\r')))
            .Where(l => l.Text.Trim().Length > 0)
            .ToList();
        if (lines.Count == 0)
            throw new BadRequestException("Dosyada okunacak satır yok.");
        if (lines.Count > MaxRows)
            throw new BadRequestException($"Dosya en fazla {MaxRows} satır içerebilir.");
        return lines;
    }

    private static string Decode(byte[] data, string? encodingName)
    {
        var encoding = Encoding.GetEncoding(encodingName ?? "UTF-8");
        using var reader = new StreamReader(new MemoryStream(data), encoding, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
