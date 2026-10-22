using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class QuestionOutcome
{
    public Guid ExamQuestionId { get; set; }
    public ExamQuestion ExamQuestion { get; set; } = null!;

    public Guid LearningOutcomeId { get; set; }
    public LearningOutcome LearningOutcome { get; set; } = null!;

    public LinkStatus Status { get; set; } = LinkStatus.Approved;
    public LinkSource Source { get; set; } = LinkSource.Manual;

    public decimal? Confidence { get; set; }
    public string? Rationale { get; set; }
    public string? AiModel { get; set; }

    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
}
