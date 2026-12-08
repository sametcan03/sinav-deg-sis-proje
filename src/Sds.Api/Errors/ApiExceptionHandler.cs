using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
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
            _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu.")
        };

        Guid? reference = null;
        if (status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Beklenmeyen hata: {Path}", httpContext.Request.Path);
            // Dekanlığın izlediği hata kaydı (denetim kaydında "Hata"); kullanıcıya kayıt numarası verilir.
            reference = await Sds.Application.Audit.ErrorLog.RecordAsync(httpContext.RequestServices, exception,
                httpContext.Request.Method, httpContext.Request.Path, httpContext.Connection.RemoteIpAddress?.ToString());
        }

        httpContext.Response.StatusCode = status;
        var details = new ProblemDetails { Status = status, Title = title };
        if (reference is { } r)
            details.Extensions["errorId"] = r;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = details });
    }
}
