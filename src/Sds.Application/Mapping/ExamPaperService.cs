using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Mapping;

/// <summary>Sınav kağıdı (soruların kendisi): PDF, DOCX, TXT dosyası ya da düz metin. Yeni yükleme öncekinin yerini alır.</summary>
public class ExamPaperService(IAppDbContext db, ICurrentUser currentUser, ExamAccess access, IDocumentTextExtractor extractor)
{
    public const long MaxFileBytes = 20 * 1024 * 1024;
    private const int PreviewLength = 1000;

    public record PaperContent(ExamFile File, byte[] Data, string Text);

    public async Task<ExamPaperDto> UploadAsync(Guid examId, string fileName, byte[] data, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        if (data.Length == 0)
            throw new BadRequestException("Dosya boş.");
        if (data.Length > MaxFileBytes)
            throw new BadRequestException($"Dosya en fazla {MaxFileBytes / 1024 / 1024} MB olabilir.");

        ExtractedDocument extracted;
        try
        {
            extracted = extractor.Extract(fileName, data);
        }
        catch (NotSupportedException ex)
        {
            throw new BadRequestException(ex.Message);
        }
        catch (Exception ex) when (ex is not AppException)
        {
            throw new BadRequestException("Dosya okunamadı; bozuk ya da şifreli olabilir.");
        }
        if (extracted.Text.Trim().Length == 0 && extracted.MediaType != "application/pdf")
            throw new BadRequestException("Dosyada metin bulunamadı.");

        return await SaveAsync(exam, Path.GetFileName(fileName), extracted.MediaType, data, extracted.Text, ct);
    }

    public async Task<ExamPaperDto> SetTextAsync(Guid examId, ExamPaperTextRequest request, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        var text = request.Text.Trim();
        return await SaveAsync(exam, "sinav-kagidi.txt", "text/plain", Encoding.UTF8.GetBytes(text), text, ct);
    }

    public async Task<ExamPaperDto> GetAsync(Guid examId, CancellationToken ct)
    {
        await access.GetVisibleAsync(examId, ct);
        var paper = await LoadAsync(examId, ct) ?? throw new NotFoundException("Sınav kağıdı yüklenmemiş.");
        return ToDto(paper.File, paper.Text);
    }

    public async Task DeleteAsync(Guid examId, CancellationToken ct)
    {
        var exam = await access.GetManageableAsync(examId, ct);
        EnsureEditable(exam);
        var files = await db.ExamFiles.Where(f => f.ExamId == examId && f.Kind == FileKind.ExamPaper).ToListAsync(ct);
        if (files.Count == 0)
            throw new NotFoundException("Sınav kağıdı yüklenmemiş.");
        db.ExamFiles.RemoveRange(files);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Kağıdın ham içeriği ve çıkarılmış metni; yüklenmemişse null.</summary>
    public async Task<PaperContent?> LoadAsync(Guid examId, CancellationToken ct)
    {
        var file = await db.ExamFiles.AsNoTracking()
            .Include(f => f.Content)
            .Where(f => f.ExamId == examId && f.Kind == FileKind.ExamPaper)
            .OrderByDescending(f => f.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (file?.Content is null)
            return null;

        var text = file.ContentType == "text/plain"
            ? Encoding.UTF8.GetString(file.Content.Data)
            : extractor.Extract(file.OriginalFileName, file.Content.Data).Text;
        return new PaperContent(file, file.Content.Data, text);
    }

    private async Task<ExamPaperDto> SaveAsync(
        Exam exam, string fileName, string contentType, byte[] data, string text, CancellationToken ct)
    {
        var previous = await db.ExamFiles.Where(f => f.ExamId == exam.Id && f.Kind == FileKind.ExamPaper).ToListAsync(ct);
        if (previous.Count > 0)
        {
            db.ExamFiles.RemoveRange(previous);
            await db.SaveChangesAsync(ct);
        }

        var file = new ExamFile
        {
            ExamId = exam.Id,
            Kind = FileKind.ExamPaper,
            OriginalFileName = fileName.Length > 255 ? fileName[..255] : fileName,
            ContentType = contentType,
            SizeBytes = data.Length,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(data)),
            UploadedByUserId = currentUser.UserId ?? throw new UnauthorizedException(),
            Content = new ExamFileContent { Data = data }
        };
        db.ExamFiles.Add(file);

        // Soru metinleri kağıttan alınır; soru sayısının dışında kalanlar yok sayılır.
        var parsed = QuestionTextParser.Parse(text);
        var questions = await db.ExamQuestions.Where(q => q.ExamId == exam.Id).ToListAsync(ct);
        foreach (var q in questions)
            if (parsed.TryGetValue(q.Number, out var questionText))
                q.Text = questionText;
        await db.SaveChangesAsync(ct);
        return ToDto(file, text) with { ParsedQuestionCount = parsed.Count };
    }

    private static ExamPaperDto ToDto(ExamFile file, string text) =>
        new(file.Id, file.OriginalFileName, file.ContentType, file.SizeBytes, file.CreatedAt,
            text.Length, text.Length > PreviewLength ? text[..PreviewLength] + "…" : text);

    private static void EnsureEditable(Exam exam)
    {
        if (exam.Status == ExamStatus.Archived)
            throw new ConflictException("Arşivlenmiş sınavda değişiklik yapılamaz.");
    }
}
