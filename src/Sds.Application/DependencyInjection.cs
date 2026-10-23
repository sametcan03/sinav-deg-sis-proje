using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Auth;
using Sds.Application.Organization;

namespace Sds.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<FacultyService>();
        services.AddScoped<DepartmentService>();
        return services;
    }
}
