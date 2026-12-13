using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Sds.Application.Common;

namespace Sds.Web.Infrastructure;

/// <summary>
/// İş kuralı hatalarını (AppException) kullanıcıya gösterir: form gönderiminde mesajla birlikte önceki
/// sayfaya döner; sayfa açarken uygun hata sayfasını (404, 403...) gösterir.
/// </summary>
internal sealed class UygulamaHataFiltresi(ITempDataDictionaryFactory geciciVeri) : IExceptionFilter
{
    public void OnException(ExceptionContext baglam)
    {
        if (baglam.Exception is not UygulamaHatasi ex)
            return;

        var http = baglam.HttpContext;
        if (HttpMethods.IsPost(http.Request.Method))
        {
            var veri = geciciVeri.GetTempData(http);
            veri.Bildirim(BildirimCesiti.Hata, ex.Message);
            // Hatalı alan biliniyorsa sayfa, formun diğer değerlerini geri yükleyip yalnızca bu alanı temizler.
            if (ex is HataliIstekHatasi { Alan: { } alan })
                veri.BildirimAlanlari([alan]);
            var yonlendiren = http.Request.Headers.Referer.ToString();
            baglam.Result = Uri.TryCreate(yonlendiren, UriKind.Absolute, out var uri) && uri.Host == http.Request.Host.Host
                ? new RedirectResult(uri.PathAndQuery + uri.Fragment)
                : new RedirectToActionResult("Liste", "Anasayfa", null);
        }
        else
        {
            baglam.Result = new ViewResult
            {
                ViewName = "Hata",
                StatusCode = ex.DurumKodu,
                ViewData = new ViewDataDictionary(
                    new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(), baglam.ModelState)
                {
                    Model = new Models.HataGorunumModeli(ex.DurumKodu, ex.Message)
                }
            };
        }
        baglam.ExceptionHandled = true;
    }
}

public enum BildirimCesiti { Basari, Hata, Bilgi }

public static class BildirimUzantilari
{
    private const string Anahtar = "flash";

    public static void Bildirim(this ITempDataDictionary geciciVeri, BildirimCesiti cesit, string mesaj) =>
        geciciVeri[Anahtar] = $"{cesit}|{mesaj}";

    private const string AlanlarAnahtari = "flash-fields";

    /// <summary>Hatalı form alanları (ad listesi); görünüm bunları işaretler ve temizler.</summary>
    public static void BildirimAlanlari(this ITempDataDictionary geciciVeri, IEnumerable<string> alanlar) =>
        geciciVeri[AlanlarAnahtari] = string.Join(",", alanlar);

    public static string BildirimAlanlariOku(this ITempDataDictionary geciciVeri) => geciciVeri[AlanlarAnahtari] as string ?? "";

    public static (BildirimCesiti Cesit, string Mesaj)? BildirimOku(this ITempDataDictionary geciciVeri) =>
        geciciVeri[Anahtar] is string value && value.Split('|', 2) is [var cesit, var mesaj] && Enum.TryParse<BildirimCesiti>(cesit, out var k)
            ? (k, mesaj)
            : null;
}
