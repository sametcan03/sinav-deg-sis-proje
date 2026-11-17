using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>Öğretim elemanının derse ataması ve görevi (sorumlu ya da yardımcı).</summary>
public class CourseInstructor
{
    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public CourseRole Role { get; set; } = CourseRole.Responsible;
}
