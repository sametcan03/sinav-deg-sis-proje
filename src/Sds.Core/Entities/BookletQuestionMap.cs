namespace Sds.Core.Entities;

public class BookletQuestionMap
{
    public Guid ExamId { get; set; }
    public string Booklet { get; set; } = string.Empty;
    public int Position { get; set; }
    public int QuestionNumber { get; set; }
}
