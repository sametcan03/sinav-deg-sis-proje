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

/// <param name="SuggestedCount">Sınıf listesinde bulunamayıp benzer öğrenci önerilen satırlar (elle onaylanmalı).</param>
public record OpticalImportResultDto(
    Guid FileId, string FileName, int RowCount, int MatchedCount, int NewStudentCount,
    int DuplicateCount, int UnmatchedCount, int GradedCount, List<string> Warnings, int SuggestedCount = 0);

public record OpticalRecordDto(
    Guid Id, int RowNumber, string RawStudentNo, string RawFullName, string? Booklet,
    string Answers, string MatchStatus, Guid? StudentId, string? StudentNo, string? StudentName, string? Note,
    bool IsManual = false);

/// <summary>Optikte okunmayan (ya da kağıdı okutulamayan) öğrencinin cevaplarının ekrandan girilmesi.</summary>
public class ManualAnswerRequest
{
    [Required, StringLength(20)]
    public string StudentNo { get; init; } = string.Empty;

    /// <summary>Öğrenci kayıtlı değilse oluşturulurken kullanılır.</summary>
    [StringLength(200)]
    public string? FullName { get; init; }

    /// <summary>Kitapçık harfi (tek kitapçıkta boş bırakılabilir).</summary>
    [StringLength(1)]
    public string? Booklet { get; init; }

    /// <summary>Soru sırasıyla şıklar, ör. "ABCD-E"; "-" ya da boşluk = boş. Eksik kalan sorular boş sayılır.</summary>
    [StringLength(400)]
    public string? Answers { get; init; }
}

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

/// <param name="Attendance">Present ya da Absent (sınıf listesinde olup sınava girmeyen).</param>
/// <param name="AdjustmentTotal">Ek puanların (bonus, proje) toplamı.</param>
/// <param name="Letter">Düzeltilmiş puanın harf karşılığı (100'e ölçeklenir).</param>
public record ExamResultDto(
    Guid Id, Guid StudentId, string StudentNo, string StudentName, string? Booklet,
    int CorrectCount, int WrongCount, int BlankCount, decimal? RawScore, decimal? FinalScore,
    string Attendance = "Present", decimal AdjustmentTotal = 0, string? Letter = null);

public record ExamAnswerDto(int QuestionNumber, string? GivenOption, string CorrectOptions, bool IsCorrect, bool IsCanceled, decimal Score);

public record ExamResultDetailDto(ExamResultDto Result, List<ExamAnswerDto> Answers);

// ---------- Sınıf listesi ----------

public record ClassListFileDto(Guid Id, string FileName, long SizeBytes, DateTime UploadedAt);

/// <param name="HasOpticalRecord">Bir optik satırla eşleşmiş (çoktan seçmeli).</param>
/// <param name="Attendance">Present, Absent ya da henüz sonuç yoksa null.</param>
public record ClassListEntryDto(Guid StudentId, string StudentNo, string FullName, bool HasOpticalRecord, string? Attendance);

/// <param name="AddedCount">Son yüklemede listeye eklenen öğrenci sayısı.</param>
public record ClassListDto(List<ClassListFileDto> Files, List<ClassListEntryDto> Students, int AddedCount, List<string> Warnings);

// ---------- Ek puanlar ----------

public record ScoreAdjustmentDto(
    Guid Id, Guid ResultId, Guid StudentId, string StudentNo, string StudentName,
    string Kind, decimal Amount, string Reason, DateTime CreatedAt);

public record AdjustmentResultDto(int AffectedCount, List<string> Warnings);

public class BonusRequest
{
    /// <summary>Eklenecek puan (negatif olabilir, ör. kopya cezası).</summary>
    [Range(-100, 100)]
    public decimal Amount { get; init; }

    [StringLength(500)]
    public string? Reason { get; init; }

    /// <summary>Boşsa sınava giren tüm öğrencilere verilir.</summary>
    public List<Guid>? StudentIds { get; init; }
}

// ---------- Açık uçlu notlar ----------

/// <param name="HasQuestionScores">Dosyada soru bazında puan (S1..Sn) vardı.</param>
public record OpenEndedImportResultDto(
    string FileName, int RowCount, int GradedCount, int AbsentCount, int NewStudentCount,
    bool HasQuestionScores, List<string> Warnings);

public class OpenEndedScoreRequest
{
    /// <summary>Toplam not; null ise öğrenci sınava girmemiş sayılır. QuestionScores verilirse dikkate alınmaz.</summary>
    [Range(0, 1000)]
    public decimal? RawScore { get; init; }

    /// <summary>Soru sırasına göre puanlar (isteğe bağlı).</summary>
    public List<decimal?>? QuestionScores { get; init; }

    /// <summary>Girilmiş notu değiştirme gerekçesi; tamamlanmış sınavda zorunlu.</summary>
    [StringLength(500)]
    public string? Reason { get; init; }
}
