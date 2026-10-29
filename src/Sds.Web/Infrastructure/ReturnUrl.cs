using Microsoft.AspNetCore.Mvc;

namespace Sds.Web.Infrastructure;

public static class ReturnUrl
{
    /// <summary>İstekte yerel bir "returnUrl" alanı varsa oraya yönlendirir, yoksa verilen sonucu döner.</summary>
    public static IActionResult ReturnOr(this Controller controller, IActionResult fallback)
    {
        var request = controller.Request;
        string? url = request.HasFormContentType ? request.Form["returnUrl"].ToString() : null;
        if (string.IsNullOrEmpty(url))
            url = request.Query["returnUrl"].ToString();
        return !string.IsNullOrEmpty(url) && controller.Url.IsLocalUrl(url) ? controller.Redirect(url) : fallback;
    }
}
