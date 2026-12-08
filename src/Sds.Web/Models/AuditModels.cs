using Sds.Application.Audit;
using Sds.Application.Common;

namespace Sds.Web.Models;

public class AuditLogFilter
{
    public string? UserEmail { get; set; }
    public string? Action { get; set; }
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;

    public static readonly string[] Actions = ["Create", "Update", "Delete", "HardDelete", "Login", "LoginFailed", "Lock", "Unlock", "Archive", "Export", "AiCall", "Error"];
    public static readonly string[] EntityTypes =
        ["User", "Faculty", "Department", "Course", "CourseInstructor", "Exam", "ExamQuestion", "AnswerKey", "OpticalTemplate",
         "ExamFile", "ExamResult", "Student", "LearningOutcome", "QuestionOutcome", "ExamAnalysis"];
}

public record AuditLogListViewModel(AuditLogFilter Filter, PagedResult<AuditLogDto> Result)
{
    public int PageCount => (int)Math.Ceiling(Result.TotalCount / (double)Result.PageSize);
}
