using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

public record CourseInstructorDto(Guid UserId, string FullName);

/// <param name="MidtermWeight">Dönem notunda vizenin yüzde ağırlığı (kalanı final/bütünleme).</param>
public record CourseDto(
    Guid Id, string Code, string Name, string AcademicYear, string Term,
    Guid DepartmentId, string DepartmentName, string FacultyName,
    List<CourseInstructorDto> Instructors, int MidtermWeight = 40);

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

    /// <summary>Dönem notunda vizenin yüzde ağırlığı; kalanı final (ya da bütünleme). Varsayılan 40.</summary>
    [Range(0, 100)]
    public int MidtermWeight { get; init; } = 40;
}

public class AssignInstructorRequest
{
    [Required]
    public Guid UserId { get; init; }
}

public class CourseWeightRequest
{
    /// <summary>Vizenin yüzde ağırlığı (0-100); final/bütünleme kalan yüzdedir.</summary>
    [Range(0, 100)]
    public int MidtermWeight { get; init; } = 40;
}
