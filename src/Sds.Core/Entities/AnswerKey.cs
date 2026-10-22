using Sds.Core.Common;

namespace Sds.Core.Entities;

public class AnswerKey : BaseEntity
{
    public Guid ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public string Booklet { get; set; } = string.Empty;

    public ICollection<AnswerKeyItem> Items { get; set; } = new List<AnswerKeyItem>();
}
