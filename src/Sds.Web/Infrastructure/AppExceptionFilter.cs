using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Sds.Application.Common;

namespace Sds.Web.Infrastructure;

/// <summary>
/// İş kuralı hatalarını (AppException) kullanıcıya gösterir: form gönderiminde mesajla birlikte önceki
/// sayfaya döner; sayfa açarken uygun hata sayfasını (404, 403...) gösterir.
/// </summary>
internal sealed class AppExceptionFilter(ITempDataDictionaryFactory tempData) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not AppException ex)
            return;

        var http = context.HttpContext;
        if (HttpMethods.IsPost(http.Request.Method))
        {
            tempData.GetTempData(http).Flash(FlashKind.Error, ex.Message);
            var referer = http.Request.Headers.Referer.ToString();
            context.Result = Uri.TryCreate(referer, UriKind.Absolute, out var uri) && uri.Host == http.Request.Host.Host
                ? new RedirectResult(uri.PathAndQuery + uri.Fragment)
                : new RedirectToActionResult("Index", "Home", null);
        }
        else
        {
            context.Result = new ViewResult
            {
                ViewName = "Error",
                StatusCode = ex.StatusCode,
                ViewData = new ViewDataDictionary(
                    new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(), context.ModelState)
                {
                    Model = new Models.ErrorViewModel(ex.StatusCode, ex.Message)
                }
            };
        }
        context.ExceptionHandled = true;
    }
}

public enum FlashKind { Success, Error, Info }

public static class FlashExtensions
{
    private const string Key = "flash";

    public static void Flash(this ITempDataDictionary tempData, FlashKind kind, string message) =>
        tempData[Key] = $"{kind}|{message}";

    public static (FlashKind Kind, string Message)? ReadFlash(this ITempDataDictionary tempData) =>
        tempData[Key] is string value && value.Split('|', 2) is [var kind, var message] && Enum.TryParse<FlashKind>(kind, out var k)
            ? (k, message)
            : null;
}
