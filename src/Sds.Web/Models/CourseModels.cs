using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Organization;
using Sds.Application.Outcomes;
using Sds.Application.Users;
using Sds.Core.Enums;

namespace Sds.Web.Models;

/// <param name="Blockers">Sınav türü → henüz açılamama nedeni (ör. final için "önce vize tamamlanmalı").</param>
public record CourseDetailsViewModel(
    CourseDto Course, bool CanManage, List<LearningOutcomeDto> Outcomes, List<ExamDto> Exams, List<UserDto> AssignableInstructors,
    Dictionary<string, string>? Blockers = null);

public record CourseFormViewModel(CourseDto? Course, List<DepartmentDto> Departments, CourseRequest? Posted = null)
{
    public string Code => Posted?.Code ?? Course?.Code ?? "";
    public string Name => Posted?.Name ?? Course?.Name ?? "";
    public string AcademicYear => Posted?.AcademicYear ?? Course?.AcademicYear ?? DefaultYear();
    public string Term => Posted?.Term.ToString() ?? Course?.Term ?? nameof(Core.Enums.Term.Fall);
    public Guid? DepartmentId => Posted?.DepartmentId ?? Course?.DepartmentId;
    public int MidtermWeight => Posted?.MidtermWeight ?? Course?.MidtermWeight ?? 40;

    private static string DefaultYear()
    {
        var now = DateTime.Today;
        var start = now.Month >= 8 ? now.Year : now.Year - 1;
        return $"{start}-{start + 1}";
    }
}

public record OutcomeEditViewModel(Guid CourseId, string CourseTitle, LearningOutcomeDto Outcome);
