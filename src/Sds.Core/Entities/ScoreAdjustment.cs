using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class ScoreAdjustment : BaseEntity
{
    public Guid ExamResultId { get; set; }
    public ExamResult ExamResult { get; set; } = null!;

    public AdjustmentKind Kind { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;

    public Guid CreatedByUserId { get; set; }
}
