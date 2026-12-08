using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Audit;
using Sds.Application.Auth;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.OpticalTemplates;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Application.Organization;
using Sds.Application.Users;

namespace Sds.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<ScoreGridService>();
        services.AddScoped<AnswerKeyParseService>();
        services.AddScoped<TermComparisonService>();
        services.AddScoped<OrganizationReportService>();
        services.AddScoped<ReportHeaderService>();
        services.AddScoped<QuestionBankService>();
        services.AddScoped<Sds.Application.Recovery.RecoveryService>();
        services.AddScoped<Sds.Application.Improvements.ImprovementService>();
        services.AddScoped<FacultyService>();
        services.AddScoped<DepartmentService>();
        services.AddScoped<UserService>();
        services.AddScoped<PasswordResetRequestService>();
        services.AddScoped<OrgScope>();
        services.AddScoped<CourseScope>();
        services.AddScoped<CourseService>();
        services.AddScoped<CourseFailureService>();
        services.AddScoped<Auth.PasswordResetCodeService>();
        services.AddScoped<Approvals.ApprovalService>();
        services.AddScoped<Terms.AcademicTermService>();
        services.AddScoped<ExamAccess>();
        services.AddScoped<ExamService>();
        services.AddScoped<GradingService>();
        services.AddScoped<GradingRulesService>();
        services.AddScoped<AnswerKeyService>();
        services.AddScoped<OpticalImportService>();
        services.AddScoped<ResultService>();
        services.AddScoped<ClassListService>();
        services.AddScoped<AdjustmentService>();
        services.AddScoped<OpenEndedScoreService>();
        services.AddScoped<OutcomeService>();
        services.AddScoped<Bologna.BolognaImportService>();
        services.AddScoped<ExamPaperService>();
        services.AddScoped<OutcomeMappingService>();
        services.AddScoped<ReportService>();
        services.AddScoped<TermReportService>();
        services.AddScoped<OpticalTemplateService>();
        services.AddScoped<AuditLogService>();
        services.AddScoped<Sds.Application.Audit.ExportAudit>();
        return services;
    }
}
