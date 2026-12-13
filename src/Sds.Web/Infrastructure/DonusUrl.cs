using Microsoft.AspNetCore.Mvc;

namespace Sds.Web.Infrastructure;

public static class DonusUrl
{
    /// <summary>İstekte yerel bir "returnUrl" alanı varsa oraya yönlendirir, yoksa verilen sonucu döner.</summary>
    public static IActionResult VeyaDon(this Controller controller, IActionResult yedek)
    {
        var istek = controller.Request;
        string? url = istek.HasFormContentType ? istek.Form["returnUrl"].ToString() : null;
        if (string.IsNullOrEmpty(url))
            url = istek.Query["returnUrl"].ToString();
        return !string.IsNullOrEmpty(url) && controller.Url.IsLocalUrl(url) ? controller.Redirect(url) : yedek;
    }
}
