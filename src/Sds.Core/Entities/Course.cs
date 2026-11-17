using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class Course : BaseEntity, ISoftDeletable
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public Guid AcademicTermId { get; set; }
    public AcademicTerm AcademicTerm { get; set; } = null!;

    /// <summary>Programdaki yarıyılı (1-12).</summary>
    public int? Semester { get; set; }

    /// <summary>Ulusal kredi.</summary>
    public decimal? Credit { get; set; }

    /// <summary>AKTS (ECTS).</summary>
    public decimal? Ects { get; set; }

    /// <summary>Dönem notunda ara sınavın (vize) yüzde ağırlığı; kalanı final (ya da bütünleme) sınavınındır.</summary>
    public int MidtermWeight { get; set; } = 40;

    /// <summary>
    /// Değerlendirme planı (jsonb): bileşen türü ve yüzde ağırlığı, ör. [{"type":"Midterm","weight":30},{"type":"Project","weight":20},{"type":"Final","weight":50}].
    /// Bütünleme plana girmez, finalin yerine sayılır. Boşsa plan vize + final (<see cref="MidtermWeight"/>).
    /// </summary>
    public string? AssessmentPlan { get; set; }

    public Guid DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }

    public ICollection<CourseInstructor> Instructors { get; set; } = new List<CourseInstructor>();
    public ICollection<Exam> Exams { get; set; } = new List<Exam>();
}
