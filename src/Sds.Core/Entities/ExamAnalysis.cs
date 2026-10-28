using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>Sınav sonuçları için yapay zekanın ürettiği yorum (JSON). Her üretim yeni bir kayıttır; raporda en yenisi gösterilir.</summary>
public class ExamAnalysis : BaseEntity
{
    public Guid ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public string Content { get; set; } = string.Empty;
    public string AiModel { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
}
