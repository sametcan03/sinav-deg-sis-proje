using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Common;

namespace Sds.Api.Errors;

/// <summary>Fırlatılan hataları tek yerde standart ProblemDetails (RFC 7807) yanıtına çevirir.</summary>
internal sealed class ApiHataIsleyicisi(
    IProblemDetailsService sorunlar,
    ILogger<ApiHataIsleyicisi> gunlukcu) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpBaglami, Exception hata, CancellationToken iptalBelirteci)
    {
        var (durum, baslik) = hata switch
        {
            UygulamaHatasi uygulama => (uygulama.DurumKodu, uygulama.Message),
            _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu.")
        };

        Guid? basvuru = null;
        if (durum == StatusCodes.Status500InternalServerError)
        {
            gunlukcu.LogError(hata, "Beklenmeyen hata: {Path}", httpBaglami.Request.Path);
            // Dekanlığın izlediği hata kaydı (denetim kaydında "Hata"); kullanıcıya kayıt numarası verilir.
            basvuru = await Sds.Application.Audit.HataGunlugu.KayitAsync(httpBaglami.RequestServices, hata,
                httpBaglami.Request.Method, httpBaglami.Request.Path, httpBaglami.Connection.RemoteIpAddress?.ToString());
        }

        httpBaglami.Response.StatusCode = durum;
        var ayrintilar = new ProblemDetails { Status = durum, Title = baslik };
        if (basvuru is { } r)
            ayrintilar.Extensions["errorId"] = r;
        return await sorunlar.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpBaglami, ProblemDetails = ayrintilar });
    }
}
