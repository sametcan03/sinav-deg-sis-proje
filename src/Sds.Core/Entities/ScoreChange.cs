using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>
/// Girilmiş bir puanın değişikliği (açık uçlu soru puanı ya da toplam not). Tamamlanmış sınavda gerekçe zorunludur.
/// </summary>
public class ScoreChange : BaseEntity
{
    public Guid ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;

    /// <summary>Soru numarası; null ise toplam not.</summary>
    public int? QuestionNumber { get; set; }

    public decimal? OldScore { get; set; }
    public decimal? NewScore { get; set; }
    public string? Reason { get; set; }

    public Guid ChangedByUserId { get; set; }
}
