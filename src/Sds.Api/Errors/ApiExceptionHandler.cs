using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sds.Application.Common;

namespace Sds.Api.Errors;

/// <summary>Fırlatılan hataları tek yerde standart ProblemDetails (RFC 7807) yanıtına çevirir.</summary>
internal sealed class ApiExceptionHandler(
    IProblemDetailsService problems,
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            AppException app => (app.StatusCode, app.Message),
            DbUpdateException { InnerException: PostgresException { SqlState: "23505" } } =>
                (StatusCodes.Status409Conflict, "Bu değer zaten kayıtlı."),
            DbUpdateException { InnerException: PostgresException { SqlState: "23503" } } =>
                (StatusCodes.Status409Conflict, "Kayıt başka kayıtlarla ilişkili olduğu için işlem yapılamadı."),
            _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu.")
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Beklenmeyen hata: {Path}", httpContext.Request.Path);

        httpContext.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = status, Title = title }
        });
    }
}
