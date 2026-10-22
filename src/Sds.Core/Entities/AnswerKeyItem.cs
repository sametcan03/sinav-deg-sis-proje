namespace Sds.Core.Entities;

public class AnswerKeyItem
{
    public Guid AnswerKeyId { get; set; }
    public AnswerKey AnswerKey { get; set; } = null!;

    public int Position { get; set; }
    public string CorrectOptions { get; set; } = string.Empty;
}
