using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

/// <param name="Role">Responsible (sorumlu) ya da Assistant (yardımcı).</param>
public record CourseInstructorDto(Guid UserId, string FullName, string Role = "Responsible");

/// <summary>Derse atanabilecek öğretim elemanı (dersin fakültesinden, aktif).</summary>
public record InstructorCandidateDto(Guid Id, string FullName, string? DepartmentName);

/// <param name="MidtermWeight">Dönem notunda vizenin yüzde ağırlığı (kalanı final/bütünleme).</param>
/// <param name="Term">Fall, Spring, Summer</param>
/// <param name="TermStatus">Dersin döneminin durumu: Open, Closed, Archived. Yalnızca açık dönemde değişiklik yapılır.</param>
public record CourseDto(
    Guid Id, string Code, string Name, string AcademicYear, string Term,
    Guid DepartmentId, string DepartmentName, string FacultyName,
    List<CourseInstructorDto> Instructors, int MidtermWeight = 40,
    Guid AcademicTermId = default, string TermStatus = "Open",
    int? Semester = null, decimal? Credit = null, decimal? Ects = null,
    List<Sds.Application.Reports.PlanItemDto>? Plan = null);

public class CourseRequest
{
    [Required, StringLength(30)]
    public string Code { get; init; } = string.Empty;

    [Required, StringLength(200)]
    public string Name { get; init; } = string.Empty;

    [Range(1, 12)]
    public int? Semester { get; init; }

    [Range(0, 50)]
    public decimal? Credit { get; init; }

    [Range(0, 60)]
    public decimal? Ects { get; init; }

    /// <summary>Dersin açıldığı akademik dönem; açık olmalı.</summary>
    [Required]
    public Guid AcademicTermId { get; init; }

    [Required]
    public Guid DepartmentId { get; init; }

    /// <summary>Dönem notunda vizenin yüzde ağırlığı; kalanı final (ya da bütünleme). Boşsa dönemin not kurallarındaki varsayılan.</summary>
    [Range(0, 100)]
    public int? MidtermWeight { get; init; }
}

public class AssignInstructorRequest
{
    [Required]
    public Guid UserId { get; init; }

    /// <summary>Responsible (varsayılan) ya da Assistant.</summary>
    public CourseRole Role { get; init; } = CourseRole.Responsible;
}

/// <summary>Değerlendirme planı: bileşen türü (Midterm, Quiz, Homework, Practice, Project, Final) ve yüzde ağırlık; toplam 100.</summary>
public class AssessmentPlanRequest
{
    [Required, MinLength(1)]
    public List<Sds.Application.Reports.PlanItemDto> Components { get; init; } = [];
}

public class CourseWeightRequest
{
    /// <summary>Vizenin yüzde ağırlığı (0-100); final/bütünleme kalan yüzdedir.</summary>
    [Range(0, 100)]
    public int MidtermWeight { get; init; } = 40;
}
