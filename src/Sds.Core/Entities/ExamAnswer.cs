namespace Sds.Core.Entities;

public class ExamAnswer
{
    public Guid ExamResultId { get; set; }
    public ExamResult ExamResult { get; set; } = null!;

    public Guid ExamQuestionId { get; set; }
    public ExamQuestion ExamQuestion { get; set; } = null!;

    public string? GivenOption { get; set; }
    public decimal Score { get; set; }
}
