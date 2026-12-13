using System.Security.Claims;
using Sds.Core.Enums;

namespace Sds.Web.Infrastructure;

/// <summary>Kullanıcının çalıştığı panel. Birden çok rolü olan kullanıcı girişte panelini seçer.</summary>
public enum PanelTuru
{
    Dekanlik,
    BolumBaskanligi,
    OgretimElemani
}

/// <summary>
/// Panel seçimi yalnız arayüzü (menü ve açılış sayfası) belirler; yetkiyi değiştirmez. Seçim çerezde tutulur ve her
/// girişte sıfırlanır.
/// </summary>
public static class Paneller
{
    public const string Cerez = "sds_panel";

    public static List<PanelTuru> Kullanilabilir(ClaimsPrincipal kullanici)
    {
        var liste = new List<PanelTuru>();
        if (kullanici.DekanMi()) liste.Add(PanelTuru.Dekanlik);
        if (kullanici.BolumBaskaniMi()) liste.Add(PanelTuru.BolumBaskanligi);
        if (kullanici.IsInRole(nameof(KullaniciRolleri.OgretimElemani))) liste.Add(PanelTuru.OgretimElemani);
        return liste;
    }

    /// <summary>Seçili panel; tek paneli olan için o panel, seçim yapılmadıysa null.</summary>
    public static PanelTuru? Secili(HttpContext baglam)
    {
        var liste = Kullanilabilir(baglam.User);
        if (liste.Count == 1)
            return liste[0];
        return Enum.TryParse<PanelTuru>(baglam.Request.Cookies[Cerez], out var p) && liste.Contains(p) ? p : null;
    }

    /// <summary>Menünün çizileceği panel: seçili panel, yoksa ilk panel.</summary>
    public static PanelTuru? Aktif(HttpContext baglam) =>
        Secili(baglam) ?? Kullanilabilir(baglam.User).Cast<PanelTuru?>().FirstOrDefault();

    public static void Sec(HttpResponse yanit, PanelTuru panel, bool https) =>
        yanit.Cookies.Append(Cerez, panel.ToString(), new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = https });

    public static void Sifirla(HttpResponse yanit) => yanit.Cookies.Delete(Cerez);

    public static string Ad(PanelTuru panel) => panel switch
    {
        PanelTuru.Dekanlik => "Dekanlık Paneli",
        PanelTuru.BolumBaskanligi => "Bölüm Başkanlığı Paneli",
        _ => "Öğretim Elemanı Paneli"
    };

    public static string RolAdi(PanelTuru panel) => panel switch
    {
        PanelTuru.Dekanlik => "Dekan",
        PanelTuru.BolumBaskanligi => "Bölüm Başkanı",
        _ => "Öğretim Elemanı"
    };

    public static string Aciklama(PanelTuru panel) => panel switch
    {
        PanelTuru.Dekanlik => "Fakültenin genel bakışı, dönemler, not kuralları, bölümler ve bölüm başkanları.",
        PanelTuru.BolumBaskanligi => "Bölüm dersleri, öğretim elemanı atamaları, hesaplar ve bölüm raporu.",
        _ => "Verdiğiniz dersler: sınav, puanlama, öğrenme çıktıları ve raporlar."
    };

    public static string Ikon(PanelTuru panel) => panel switch
    {
        PanelTuru.Dekanlik => "buildings",
        PanelTuru.BolumBaskanligi => "diagram-3",
        _ => "person-video3"
    };
}
