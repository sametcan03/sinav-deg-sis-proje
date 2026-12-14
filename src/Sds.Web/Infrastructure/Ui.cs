using System.Globalization;
using System.Security.Claims;
using Sds.Core.Enums;
using Sds.Web.Security;

namespace Sds.Web.Infrastructure;

/// <summary>Görünümlerde kullanılan Türkçe etiketler ve küçük biçimlendirme yardımcıları.</summary>
public static class Ui
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string Rol(string rol) => rol switch
    {
        nameof(KullaniciRolleri.Dekan) => "Dekanlık Yönetimi",
        nameof(KullaniciRolleri.BolumBaskani) => "Bölüm Başkanlığı",
        nameof(KullaniciRolleri.OgretimElemani) => "Öğretim Elemanı",
        _ => rol
    };

    public static string Donem(string donem) => donem switch
    {
        nameof(Core.Enums.Donem.Guz) => "Güz",
        nameof(Core.Enums.Donem.Bahar) => "Bahar",
        nameof(Core.Enums.Donem.Yaz) => "Yaz",
        _ => donem
    };

    public static string DonemDurumu(string durum) => durum switch
    {
        nameof(Core.Enums.DonemDurumu.Acik) => "Açık",
        nameof(Core.Enums.DonemDurumu.Kapali) => "Kapalı",
        nameof(Core.Enums.DonemDurumu.Arsivlenen) => "Arşiv",
        _ => durum
    };

    public static string DonemDurumRozeti(string durum) => durum switch
    {
        nameof(Core.Enums.DonemDurumu.Acik) => "text-bg-success",
        nameof(Core.Enums.DonemDurumu.Kapali) => "text-bg-warning",
        _ => "text-bg-secondary"
    };

    public static string SinavTuru(string tur) => tur switch
    {
        nameof(Core.Enums.SinavTuru.Vize) => "Vize",
        nameof(Core.Enums.SinavTuru.Final) => "Final",
        nameof(Core.Enums.SinavTuru.Butunleme) => "Bütünleme",
        nameof(Core.Enums.SinavTuru.Proje) => "Proje",
        nameof(Core.Enums.SinavTuru.Odev) => "Ödev",
        nameof(Core.Enums.SinavTuru.Uygulama) => "Uygulama",
        nameof(Core.Enums.SinavTuru.KisaSinav) => "Kısa Sınav",
        _ => tur
    };

    /// <summary>Değerlendirme planı kısa metni: "Vize %40 · Final %60".</summary>
    public static string Plan(IEnumerable<Sds.Application.Reports.PlanOgeDto>? plan, int vizeAgirligi = 40) =>
        plan is null || !plan.Any()
            ? $"Vize %{vizeAgirligi} · Final %{100 - vizeAgirligi}"
            : Sds.Application.Grading.DegerlendirmePlani.Acikla(
                plan.Select(Sds.Application.Grading.NotKurallariServisi.BilesenYap), t => SinavTuru(t.ToString()));

    public static string Bicim(string bicim) => bicim switch
    {
        nameof(SinavBicimi.CokluSecim) => "Çoktan seçmeli",
        nameof(SinavBicimi.AcikBiten) => "Açık uçlu",
        nameof(SinavBicimi.Karma) => "Karma",
        _ => bicim
    };

    public static (string Metin, string Css) Durum(string durum) => durum switch
    {
        nameof(SinavDurumu.Taslak) => ("Taslak", "secondary"),
        nameof(SinavDurumu.Tamamlanan) => ("Tamamlandı", "primary"),
        nameof(SinavDurumu.Kilitli) => ("Kilitli", "warning"),
        nameof(SinavDurumu.Arsivlenen) => ("Arşivlendi", "dark"),
        _ => (durum, "light")
    };

    public static (string Metin, string Css) DurumEslestir(string durum) => durum switch
    {
        nameof(Core.Enums.EslestirmeDurumu.OtomatikEslesen) => ("Eşleşti", "success"),
        nameof(Core.Enums.EslestirmeDurumu.ElleEslesen) => ("Elle eşleşti", "success"),
        nameof(Core.Enums.EslestirmeDurumu.Eslesmeyen) => ("Eşleşmedi", "danger"),
        nameof(Core.Enums.EslestirmeDurumu.Yinelenen) => ("Tekrar", "warning"),
        nameof(Core.Enums.EslestirmeDurumu.Yoksayilan) => ("Çıkarıldı", "secondary"),
        nameof(Core.Enums.EslestirmeDurumu.OnerilenEslestirme) => ("Önerildi", "info"),
        _ => (durum, "light")
    };

    public static (string Metin, string Css) BaglantiDurumu(string durum) => durum switch
    {
        nameof(Core.Enums.BaglantiDurumu.Onayli) => ("Onaylı", "success"),
        nameof(Core.Enums.BaglantiDurumu.Onerilen) => ("Öneri", "info"),
        nameof(Core.Enums.BaglantiDurumu.Reddedilen) => ("Reddedildi", "secondary"),
        _ => (durum, "light")
    };

    /// <summary>Başarı yüzdesine göre renk: &lt;50 kırmızı, 50-70 turuncu, ≥70 yeşil.</summary>
    public static string OranCss(decimal? oran) => oran switch
    {
        null => "secondary",
        < 50 => "danger",
        < 70 => "warning",
        _ => "success"
    };

    public static string Islem(string islem) => islem switch
    {
        "Create" => "Oluşturma",
        "Update" => "Güncelleme",
        "Delete" => "Silme",
        "HardDelete" => "Kalıcı silme",
        "Login" => "Giriş",
        "LoginFailed" => "Hatalı giriş",
        "Lock" => "Kilitleme",
        "Unlock" => "Kilit açma",
        "Archive" => "Arşivleme",
        "Export" => "Dışa aktarma",
        "AiCall" => "Yapay zekâ çağrısı",
        "Error" => "Hata",
        _ => islem
    };

    public static string N(decimal value) => value.ToString("0.##", Tr);
    public static string N(decimal? value) => value is { } v ? N(v) : "—";
    public static string Yuzde(decimal? value) => value is { } v ? $"%{N(v)}" : "—";
    public static string Tarih(DateOnly value) => value.ToString("d MMMM yyyy", Tr);
    public static string TarihZamani(DateTime value) => value.ToLocalTime().ToString("dd.MM.yyyy HH:mm", Tr);
    public static string TarihZamani(DateTime? value) => value is { } v ? TarihZamani(v) : "—";

    /// <summary>Dekanlık Yönetimi: dönem, bölüm, bölüm başkanı, optik şablon, kayıtlar.</summary>
    public static bool DekanMi(this ClaimsPrincipal kullanici) => kullanici.IsInRole(nameof(KullaniciRolleri.Dekan));

    /// <summary>Bölüm Başkanlığı: ders tanımlama, öğretim elemanı atama.</summary>
    public static bool BolumBaskaniMi(this ClaimsPrincipal kullanici) => kullanici.IsInRole(nameof(KullaniciRolleri.BolumBaskani));

    /// <summary>Ders görebilen rol (öğretim elemanı ya da bölüm başkanı). Dekanlık ders görmez.</summary>
    public static bool DersKullanicisiMi(this ClaimsPrincipal kullanici) =>
        kullanici.IsInRole(nameof(KullaniciRolleri.OgretimElemani)) || kullanici.BolumBaskaniMi();

    /// <summary>Hesap ve şifre işleri.</summary>
    public static bool HesapYoneticisiMi(this ClaimsPrincipal kullanici) => kullanici.DekanMi() || kullanici.BolumBaskaniMi();

    private static readonly HashSet<string> BaslikKelimeleri =
        ["PROF", "PROF.", "DOÇ", "DOÇ.", "DR", "DR.", "ÖĞR", "ÖĞR.", "ÜYESİ", "GÖR", "GÖR.", "ARŞ", "ARŞ.", "ÖĞRETİM", "UZM", "UZM.", "OKT", "OKT."];

    /// <summary>Ad soyadın baş harfleri (unvanlar atlanır): "Dr. Öğr. Üyesi Sude Deniz" → "SD".</summary>
    public static string BasHarfler(string ad)
    {
        var kelimeler = ad.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !BaslikKelimeleri.Contains(w.ToUpper(Tr)) && char.IsLetter(w[0]))
            .ToList();
        if (kelimeler.Count == 0)
            return "?";
        var ilk = kelimeler[0][0].ToString();
        return (kelimeler.Count > 1 ? ilk + kelimeler[^1][0] : ilk).ToUpper(Tr);
    }

    /// <summary>Harf notunun rengi: geçer harfler yeşil/mavi, koşullu turuncu, kalan kırmızı.</summary>
    public static string HarfCss(string? harf) => harf switch
    {
        "AA" or "BA" => "letter-a",
        "BB" or "CB" or "CC" => "letter-b",
        "DC" or "DD" => "letter-c",
        null or "" => "letter-none",
        _ => "letter-f"
    };

    public static string AdGoster(this ClaimsPrincipal kullanici) => kullanici.FindFirst(Talepler.Ad)?.Value ?? kullanici.FindFirst(Talepler.Eposta)?.Value ?? "";
}
