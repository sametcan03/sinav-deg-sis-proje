using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class ExamResult : BaseEntity
{
    public Guid ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;

    public AttendanceStatus Attendance { get; set; } = AttendanceStatus.Absent;

    public Guid? OpticalRecordId { get; set; }
    public OpticalRecord? OpticalRecord { get; set; }

    public string? Booklet { get; set; }
    public decimal? RawScore { get; set; }
    public decimal? FinalScore { get; set; }

    public ICollection<ExamAnswer> Answers { get; set; } = new List<ExamAnswer>();
    public ICollection<ScoreAdjustment> Adjustments { get; set; } = new List<ScoreAdjustment>();
}
