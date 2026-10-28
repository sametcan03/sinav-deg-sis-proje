using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Grading;

// ---------- Cevap anahtarı ----------

/// <param name="Answers">Kitapçıktaki sıraya göre doğru seçenekler; "" = iptal edilen soru.</param>
/// <param name="QuestionOrder">Kitapçıktaki her sıranın asıl (A kitapçığı) soru numarası.</param>
public record AnswerKeyDto(string Booklet, List<string> Answers, List<int> QuestionOrder);

public class AnswerKeyRequest
{
    /// <summary>
    /// Kitapçık sırasına göre doğru seçenekler (soru sayısı kadar). Örn. "A", "C";
    /// çoklu doğruya izin verilen sınavda "AC". Boş metin ("") o sorunun iptal edildiği anlamına gelir.
    /// </summary>
    [Required]
    public List<string> Answers { get; init; } = [];

    /// <summary>
    /// Bu kitapçıktaki 1., 2., ... sorunun A kitapçığındaki numarası. Boş bırakılırsa sıra aynı kabul edilir.
    /// A kitapçığı için verilmez.
    /// </summary>
    public List<int>? QuestionOrder { get; init; }
}

// ---------- Optik dosya ----------

public record OpticalImportResultDto(
    Guid FileId, string FileName, int RowCount, int MatchedCount, int NewStudentCount,
    int DuplicateCount, int UnmatchedCount, int GradedCount, List<string> Warnings);

public record OpticalRecordDto(
    Guid Id, int RowNumber, string RawStudentNo, string RawFullName, string? Booklet,
    string Answers, string MatchStatus, Guid? StudentId, string? StudentNo, string? StudentName, string? Note);

public class OpticalRecordMatchRequest
{
    /// <summary>Kaydın eşleşeceği öğrenci numarası (yoksa öğrenci oluşturulur). Ignore=true ise dikkate alınmaz.</summary>
    [StringLength(20)]
    public string? StudentNo { get; init; }

    /// <summary>Öğrenci adı; yeni öğrenci oluşturulursa kullanılır (boşsa optik satırdaki ad).</summary>
    [StringLength(200)]
    public string? FullName { get; init; }

    /// <summary>true: kayıt puanlamaya alınmaz.</summary>
    public bool Ignore { get; init; }
}

// ---------- Sonuçlar ----------

public record GradingSummaryDto(int GradedCount, int SkippedCount, List<int> CanceledQuestions, List<string> Warnings);

public record ExamResultDto(
    Guid Id, Guid StudentId, string StudentNo, string StudentName, string? Booklet,
    int CorrectCount, int WrongCount, int BlankCount, decimal? RawScore, decimal? FinalScore);

public record ExamAnswerDto(int QuestionNumber, string? GivenOption, string CorrectOptions, bool IsCorrect, bool IsCanceled, decimal Score);

public record ExamResultDetailDto(ExamResultDto Result, List<ExamAnswerDto> Answers);
