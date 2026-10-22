namespace Sds.Core.Entities;

public class ExamFileContent
{
    public Guid ExamFileId { get; set; }
    public ExamFile ExamFile { get; set; } = null!;

    public byte[] Data { get; set; } = [];
}
