using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class LearningOutcome : BaseEntity
{
    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public int Number { get; set; }
    public string Description { get; set; } = string.Empty;
    public OutcomeSource Source { get; set; } = OutcomeSource.Manual;
}
