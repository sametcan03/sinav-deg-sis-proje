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
            var data = tempData.GetTempData(http);
            data.Flash(FlashKind.Error, ex.Message);
            // Hatalı alan biliniyorsa sayfa, formun diğer değerlerini geri yükleyip yalnızca bu alanı temizler.
            if (ex is BadRequestException { Field: { } field })
                data.FlashFields([field]);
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

    private const string FieldsKey = "flash-fields";

    /// <summary>Hatalı form alanları (ad listesi); görünüm bunları işaretler ve temizler.</summary>
    public static void FlashFields(this ITempDataDictionary tempData, IEnumerable<string> fields) =>
        tempData[FieldsKey] = string.Join(",", fields);

    public static string ReadFlashFields(this ITempDataDictionary tempData) => tempData[FieldsKey] as string ?? "";

    public static (FlashKind Kind, string Message)? ReadFlash(this ITempDataDictionary tempData) =>
        tempData[Key] is string value && value.Split('|', 2) is [var kind, var message] && Enum.TryParse<FlashKind>(kind, out var k)
            ? (k, message)
            : null;
}
