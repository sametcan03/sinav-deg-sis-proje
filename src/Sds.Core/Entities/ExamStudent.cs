using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>Sınavın sınıf listesindeki öğrenci. Listede olup sınava girmeyen öğrenci devamsız sayılır.</summary>
public class ExamStudent : BaseEntity
{
    public Guid ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;
}
