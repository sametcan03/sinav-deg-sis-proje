using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Sds.Web.Infrastructure;

/// <summary>
/// Form güvenlik belirteci geçersizse (eski sekme, yeni sürüm yüklendi ya da giriş düğmesine iki kez basıldı)
/// çıplak "400" sayfası yerine kullanıcıyı geldiği sayfaya bir uyarıyla döndürür.
/// </summary>
internal sealed class FormSuresiFiltresi(ITempDataDictionaryFactory geciciVeri) : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext baglam)
    {
        if (baglam.Result is not IAntiforgeryValidationFailedResult)
            return;
        var http = baglam.HttpContext;
        geciciVeri.GetTempData(http).Bildirim(BildirimCesiti.Bilgi,
            "Sayfa yenilendi; işlem tamamlanmadıysa lütfen bir kez daha deneyin.");
        var yonlendiren = http.Request.Headers.Referer.ToString();
        baglam.Result = Uri.TryCreate(yonlendiren, UriKind.Absolute, out var uri) && uri.Host == http.Request.Host.Host
            ? new RedirectResult(uri.PathAndQuery)
            : new RedirectResult("/");
    }

    public void OnResultExecuted(ResultExecutedContext baglam) { }
}
