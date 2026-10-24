using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

public record CourseInstructorDto(Guid UserId, string FullName);

public record CourseDto(
    Guid Id, string Code, string Name, string AcademicYear, string Term,
    Guid DepartmentId, string DepartmentName, string FacultyName,
    List<CourseInstructorDto> Instructors);

public class CourseRequest
{
    [Required, StringLength(30)]
    public string Code { get; init; } = string.Empty;

    [Required, StringLength(200)]
    public string Name { get; init; } = string.Empty;

    /// <summary>Örn. 2026-2027</summary>
    [Required, StringLength(20)]
    public string AcademicYear { get; init; } = string.Empty;

    /// <summary>Fall, Spring, Summer</summary>
    public Term Term { get; init; }

    [Required]
    public Guid DepartmentId { get; init; }
}

public class AssignInstructorRequest
{
    [Required]
    public Guid UserId { get; init; }
}
