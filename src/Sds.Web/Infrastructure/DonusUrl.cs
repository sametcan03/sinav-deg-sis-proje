using Microsoft.AspNetCore.Mvc;

namespace Sds.Web.Infrastructure;

public static class DonusUrl
{
    /// <summary>İstekte yerel bir "donusUrl" alanı varsa oraya yönlendirir, yoksa verilen sonucu döner.</summary>
    public static IActionResult VeyaDon(this Controller controller, IActionResult yedek)
    {
        var istek = controller.Request;
        string? url = istek.HasFormContentType ? istek.Form["donusUrl"].ToString() : null;
        if (string.IsNullOrEmpty(url))
            url = istek.Query["donusUrl"].ToString();
        return !string.IsNullOrEmpty(url) && controller.Url.IsLocalUrl(url) ? controller.Redirect(url) : yedek;
    }
}
