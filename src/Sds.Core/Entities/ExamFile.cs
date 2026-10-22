using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class ExamFile : BaseEntity
{
    public Guid ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public FileKind Kind { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public string? Encoding { get; set; }

    public Guid UploadedByUserId { get; set; }

    public ExamFileContent? Content { get; set; }
}
