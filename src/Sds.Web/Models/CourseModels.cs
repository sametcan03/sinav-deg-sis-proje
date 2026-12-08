using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Organization;
using Sds.Application.Outcomes;
using Sds.Application.Terms;
using Sds.Application.Users;
using Sds.Core.Enums;

namespace Sds.Web.Models;

/// <param name="CanManage">Ders içeriğini (sınav, not) değiştirebilir: derse atanmış öğretim elemanı, açık dönem.</param>
/// <param name="CanAdminister">Dersin tanımını ve atamalarını değiştirebilir: bölümün Bölüm Başkanlığı, açık dönem.</param>
/// <param name="IsResponsible">Ders ayarlarını (öğrenme çıktıları, ağırlık) ve yardımcıları yönetir: sorumlu öğretim elemanı, açık dönem.</param>
/// <param name="Blockers">Sınav türü → henüz açılamama nedeni (ör. final için "önce vize tamamlanmalı").</param>
public record CourseDetailsViewModel(
    CourseDto Course, bool CanManage, bool CanAdminister, bool IsResponsible, List<LearningOutcomeDto> Outcomes, List<ExamDto> Exams,
    List<InstructorCandidateDto> AssignableInstructors, Dictionary<string, string>? Blockers = null,
    List<Sds.Application.Reports.TermColumnDto>? History = null);

/// <param name="Terms">Seçilebilecek dönemler: açık dönemler (düzenlemede dersin kendi dönemi de).</param>
public record CourseFormViewModel(
    CourseDto? Course, List<DepartmentDto> Departments, List<AcademicTermDto> Terms, CourseRequest? Posted = null)
{
    public string Code => Posted?.Code ?? Course?.Code ?? "";
    public string Name => Posted?.Name ?? Course?.Name ?? "";
    public Guid? AcademicTermId => Posted?.AcademicTermId ?? Course?.AcademicTermId ?? Terms.FirstOrDefault()?.Id;
    public Guid? DepartmentId => Posted?.DepartmentId ?? Course?.DepartmentId;
    /// <summary>Yeni derste boş: dönemin not kurallarındaki varsayılan kullanılır.</summary>
    public int? MidtermWeight => Posted?.MidtermWeight ?? Course?.MidtermWeight;
    public int? Semester => Posted?.Semester ?? Course?.Semester;
    public decimal? Credit => Posted?.Credit ?? Course?.Credit;
    public decimal? Ects => Posted?.Ects ?? Course?.Ects;
}

public record OutcomeEditViewModel(Guid CourseId, string CourseTitle, LearningOutcomeDto Outcome);

/// <param name="Tab">"inbox" (onayıma düşenler) ya da "mine" (taleplerim).</param>
public record ApprovalsPageViewModel(
    List<Sds.Application.Approvals.ApprovalRequestDto> Inbox, List<Sds.Application.Approvals.ApprovalRequestDto> Mine,
    bool CanDecide, string Tab);
