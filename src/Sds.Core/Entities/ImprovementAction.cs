using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>
/// İyileştirme önerisi ya da önlem (6.1, 7.3). Yapay zekâ önerisi (Source=Ai) ilgili çıktı, soru ve orana dayanır ve
/// sınav istatistikleriyle karşılaştırılarak doğrulanır. Öğretim elemanı kabul eder, düzenler, reddeder ya da kendi
/// değerlendirmesini (Source=Instructor) yazar. Kabul edilen/düzenlenen/kendi yazdığı kayıt MÜDEK önlemidir;
/// BaselineRate o andaki çıktı başarısıdır, sonraki dönemdeki etkisi buna göre ölçülür.
/// </summary>
public class ImprovementAction : BaseEntity
{
    public Guid ExamId { get; set; }
    public Exam Exam { get; set; } = null!;
    public Guid CourseId { get; set; }

    /// <summary>Ai ya da Instructor.</summary>
    public string Source { get; set; } = "Ai";

    /// <summary>Proposed, Accepted, Edited, Rejected, Own.</summary>
    public string Status { get; set; } = "Proposed";

    public string Text { get; set; } = string.Empty;
    public string? OriginalText { get; set; }
    public string? Rationale { get; set; }

    /// <summary>Dayandığı çıktı numarası (ÖÇn); yoksa null.</summary>
    public int? OutcomeNumber { get; set; }

    /// <summary>Dayandığı sorular, virgülle.</summary>
    public string QuestionNumbers { get; set; } = string.Empty;

    /// <summary>Önerinin dayandığını söylediği oran (%).</summary>
    public decimal? CitedRate { get; set; }

    /// <summary>İstatistikteki gerçek oran (çıktı başarısı ya da soru doğru oranı).</summary>
    public decimal? BaselineRate { get; set; }

    public bool Consistent { get; set; } = true;
    public string? VerificationNote { get; set; }

    public string? DecisionNote { get; set; }
    public Guid? DecidedByUserId { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? AiModel { get; set; }
    public Guid CreatedByUserId { get; set; }
}
