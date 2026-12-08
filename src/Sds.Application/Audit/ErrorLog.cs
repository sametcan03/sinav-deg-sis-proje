using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Application.Audit;

/// <summary>
/// Yönerge §2: Dekanlık "işlem ve hata kayıtlarını izler". Beklenmeyen (500) hatalar denetim kaydına "Hata" işlemiyle
/// yazılır; Denetim sayfasında İşlem = Hata filtresiyle görülür. Kayıtta yöntem, yol (sorgu dizesi olmadan), hata türü ve
/// kısaltılmış mesaj bulunur; mesajdaki e-posta ve uzun sayılar (öğrenci/T.C. numarası) maskelenir. Ayrıntılı yığın
/// izi yalnız sunucu günlüğündedir; kullanıcıya gösterilen hata numarası kaydın EntityId'sidir.
/// </summary>
public static partial class ErrorLog
{
    public const string EntityType = "Sistem";

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"\d{9,}")]
    private static partial Regex LongNumberRegex();

    public static string Summary(Exception ex, string method, string path)
    {
        var message = (ex.Message ?? "").Split('\n')[0].Trim();
        message = LongNumberRegex().Replace(EmailRegex().Replace(message, "***@***"), "***");
        var text = $"{method} {path} · {ex.GetType().Name}: {message}";
        return text.Length > 500 ? text[..500] : text;
    }

    /// <summary>Hatayı ayrı bir kapsamda yazar (isteğin veri bağlamı bozuk olabilir); yazılamazsa hata yutulur.</summary>
    public static async Task<Guid> RecordAsync(IServiceProvider services, Exception ex, string method, string path, string? ip)
    {
        var reference = Guid.NewGuid();
        try
        {
            var user = services.GetService<ICurrentUser>();
            using var scope = services.GetRequiredService<IServiceScopeFactory>().CreateScope();
            await scope.ServiceProvider.GetRequiredService<IAuditLogWriter>().WriteAsync(new AuditEntry(
                user?.UserId, user?.Email ?? "anonim", AuditActions.Error, EntityType, reference, Summary(ex, method, path), ip),
                CancellationToken.None);
        }
        catch
        {
            // Kayıt yazılamazsa (ör. veritabanı kapalı) hata yalnız sunucu günlüğünde kalır.
        }
        return reference;
    }
}
