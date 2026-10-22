using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class OpticalRecord : BaseEntity
{
    public Guid ExamId { get; set; }

    public Guid ExamFileId { get; set; }
    public ExamFile ExamFile { get; set; } = null!;

    public int RowNumber { get; set; }
    public string RawStudentNo { get; set; } = string.Empty;
    public string RawFullName { get; set; } = string.Empty;
    public string? Booklet { get; set; }
    public string RawAnswers { get; set; } = string.Empty;

    public MatchStatus MatchStatus { get; set; } = MatchStatus.Unmatched;
    public Guid? SuggestedStudentId { get; set; }
    public double? MatchScore { get; set; }
    public string? Note { get; set; }
}
