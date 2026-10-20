using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class Exam : BaseEntity
{
    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public ExamType Type { get; set; }
    public ExamFormat Format { get; set; }
    public ExamStatus Status { get; set; } = ExamStatus.Draft;

    public int QuestionCount { get; set; }
    public decimal MaxScore { get; set; } = 100;
    public int BookletCount { get; set; } = 1;
    public bool DistributePointsDynamically { get; set; } = true;
    public bool AllowMultipleCorrectOptions { get; set; }

    public Guid CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;
}
