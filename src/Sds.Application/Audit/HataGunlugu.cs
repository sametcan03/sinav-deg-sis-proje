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
public static partial class HataGunlugu
{
    public const string VarlikTuru = "Sistem";

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex EpostaDeseni();

    [GeneratedRegex(@"\d{9,}")]
    private static partial Regex UzunNumaraDeseni();

    public static string Ozet(Exception ex, string yontem, string yol)
    {
        var mesaj = (ex.Message ?? "").Split('\n')[0].Trim();
        mesaj = UzunNumaraDeseni().Replace(EpostaDeseni().Replace(mesaj, "***@***"), "***");
        var metin = $"{yontem} {yol} · {ex.GetType().Name}: {mesaj}";
        return metin.Length > 500 ? metin[..500] : metin;
    }

    /// <summary>Hatayı ayrı bir kapsamda yazar (isteğin veri bağlamı bozuk olabilir); yazılamazsa hata yutulur.</summary>
    public static async Task<Guid> KayitAsync(IServiceProvider servisler, Exception ex, string yontem, string yol, string? ip)
    {
        var basvuru = Guid.NewGuid();
        try
        {
            var kullanici = servisler.GetService<IGuncelKullanici>();
            using var kapsam = servisler.GetRequiredService<IServiceScopeFactory>().CreateScope();
            await kapsam.ServiceProvider.GetRequiredService<IDenetimGunlukYazicisi>().YazAsync(new DenetimGirdisi(
                kullanici?.KullaniciId, kullanici?.Eposta ?? "anonim", DenetimIslemleri.Hata, VarlikTuru, basvuru, Ozet(ex, yontem, yol), ip),
                CancellationToken.None);
        }
        catch
        {
            // Kayıt yazılamazsa (ör. veritabanı kapalı) hata yalnız sunucu günlüğünde kalır.
        }
        return basvuru;
    }
}
