using Sds.Core.Common;

namespace Sds.Core.Entities;

public class OpticalTemplate : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public int StudentNoStart { get; set; }
    public int StudentNoEnd { get; set; }
    public int FullNameStart { get; set; }
    public int FullNameEnd { get; set; }
    public int BookletStart { get; set; }
    public int BookletEnd { get; set; }
    public int? ExamTypeStart { get; set; }
    public int? ExamTypeEnd { get; set; }
    public int AnswersStart { get; set; }

    public int OptionCount { get; set; } = 5;
    public string BlankMarker { get; set; } = " ";
    public string MultipleMarker { get; set; } = "*";
    public string? Encoding { get; set; }
    public bool IsActive { get; set; } = true;
}
