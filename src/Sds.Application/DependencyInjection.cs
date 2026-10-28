using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Audit;
using Sds.Application.Auth;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.OpticalTemplates;
using Sds.Application.Organization;
using Sds.Application.Users;

namespace Sds.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<FacultyService>();
        services.AddScoped<DepartmentService>();
        services.AddScoped<UserService>();
        services.AddScoped<CourseScope>();
        services.AddScoped<CourseService>();
        services.AddScoped<ExamService>();
        services.AddScoped<OpticalTemplateService>();
        services.AddScoped<AuditLogService>();
        return services;
    }
}
