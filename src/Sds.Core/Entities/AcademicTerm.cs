using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>Akademik yıl içindeki bir dönem (örn. 2026-2027 Güz). Dersler bir döneme bağlıdır.</summary>
public class AcademicTerm : BaseEntity
{
    /// <summary>Örn. 2026-2027</summary>
    public string Year { get; set; } = string.Empty;
    public Term Season { get; set; }
    public TermStatus Status { get; set; } = TermStatus.Open;

    public DateTime? ClosedAt { get; set; }
    public DateTime? ArchivedAt { get; set; }

    public ICollection<Course> Courses { get; set; } = new List<Course>();
}
