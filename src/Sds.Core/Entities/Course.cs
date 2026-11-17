using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class Course : BaseEntity, ISoftDeletable
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public Guid AcademicTermId { get; set; }
    public AcademicTerm AcademicTerm { get; set; } = null!;

    /// <summary>Dönem notunda ara sınavın (vize) yüzde ağırlığı; kalanı final (ya da bütünleme) sınavınındır.</summary>
    public int MidtermWeight { get; set; } = 40;

    public Guid DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }

    public ICollection<CourseInstructor> Instructors { get; set; } = new List<CourseInstructor>();
    public ICollection<Exam> Exams { get; set; } = new List<Exam>();
}
