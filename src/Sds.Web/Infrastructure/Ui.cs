using System.Globalization;
using System.Security.Claims;
using Sds.Core.Enums;
using Sds.Web.Security;

namespace Sds.Web.Infrastructure;

/// <summary>Görünümlerde kullanılan Türkçe etiketler ve küçük biçimlendirme yardımcıları.</summary>
public static class Ui
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string Role(string role) => role switch
    {
        nameof(UserRoles.Dean) => "Dekanlık Yönetimi",
        nameof(UserRoles.DepartmentHead) => "Bölüm Başkanlığı",
        nameof(UserRoles.Instructor) => "Öğretim Elemanı",
        _ => role
    };

    public static string Term(string term) => term switch
    {
        nameof(Core.Enums.Term.Fall) => "Güz",
        nameof(Core.Enums.Term.Spring) => "Bahar",
        nameof(Core.Enums.Term.Summer) => "Yaz",
        _ => term
    };

    public static string TermStatus(string status) => status switch
    {
        nameof(Core.Enums.TermStatus.Open) => "Açık",
        nameof(Core.Enums.TermStatus.Closed) => "Kapalı",
        nameof(Core.Enums.TermStatus.Archived) => "Arşiv",
        _ => status
    };

    public static string TermStatusBadge(string status) => status switch
    {
        nameof(Core.Enums.TermStatus.Open) => "text-bg-success",
        nameof(Core.Enums.TermStatus.Closed) => "text-bg-warning",
        _ => "text-bg-secondary"
    };

    public static string ExamType(string type) => type switch
    {
        nameof(Core.Enums.ExamType.Midterm) => "Vize",
        nameof(Core.Enums.ExamType.Final) => "Final",
        nameof(Core.Enums.ExamType.Makeup) => "Bütünleme",
        nameof(Core.Enums.ExamType.Project) => "Proje",
        nameof(Core.Enums.ExamType.Homework) => "Ödev",
        nameof(Core.Enums.ExamType.Practice) => "Uygulama",
        nameof(Core.Enums.ExamType.Quiz) => "Kısa Sınav",
        _ => type
    };

    /// <summary>Değerlendirme planı kısa metni: "Vize %40 · Final %60".</summary>
    public static string Plan(IEnumerable<Sds.Application.Reports.PlanItemDto>? plan, int midtermWeight = 40) =>
        plan is null || !plan.Any()
            ? $"Vize %{midtermWeight} · Final %{100 - midtermWeight}"
            : string.Join(" · ", plan.Select(p => $"{ExamType(p.Type)}{(p.Count > 1 ? $" ({p.Count})" : "")} %{p.Weight}"));

    public static string Format(string format) => format switch
    {
        nameof(ExamFormat.MultipleChoice) => "Çoktan seçmeli",
        nameof(ExamFormat.OpenEnded) => "Açık uçlu",
        nameof(ExamFormat.Mixed) => "Karma",
        _ => format
    };

    public static (string Text, string Css) Status(string status) => status switch
    {
        nameof(ExamStatus.Draft) => ("Taslak", "secondary"),
        nameof(ExamStatus.Completed) => ("Tamamlandı", "primary"),
        nameof(ExamStatus.Locked) => ("Kilitli", "warning"),
        nameof(ExamStatus.Archived) => ("Arşivlendi", "dark"),
        _ => (status, "light")
    };

    public static (string Text, string Css) MatchStatus(string status) => status switch
    {
        nameof(Core.Enums.MatchStatus.AutoMatched) => ("Eşleşti", "success"),
        nameof(Core.Enums.MatchStatus.ManuallyMatched) => ("Elle eşleşti", "success"),
        nameof(Core.Enums.MatchStatus.Unmatched) => ("Eşleşmedi", "danger"),
        nameof(Core.Enums.MatchStatus.Duplicate) => ("Tekrar", "warning"),
        nameof(Core.Enums.MatchStatus.Ignored) => ("Çıkarıldı", "secondary"),
        nameof(Core.Enums.MatchStatus.SuggestedMatch) => ("Önerildi", "info"),
        _ => (status, "light")
    };

    public static (string Text, string Css) LinkStatus(string status) => status switch
    {
        nameof(Core.Enums.LinkStatus.Approved) => ("Onaylı", "success"),
        nameof(Core.Enums.LinkStatus.Suggested) => ("Öneri", "info"),
        nameof(Core.Enums.LinkStatus.Rejected) => ("Reddedildi", "secondary"),
        _ => (status, "light")
    };

    /// <summary>Başarı yüzdesine göre renk: &lt;50 kırmızı, 50-70 turuncu, ≥70 yeşil.</summary>
    public static string RateCss(decimal? rate) => rate switch
    {
        null => "secondary",
        < 50 => "danger",
        < 70 => "warning",
        _ => "success"
    };

    public static string Action(string action) => action switch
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
        _ => action
    };

    public static string N(decimal value) => value.ToString("0.##", Tr);
    public static string N(decimal? value) => value is { } v ? N(v) : "—";
    public static string Pct(decimal? value) => value is { } v ? $"%{N(v)}" : "—";
    public static string Date(DateOnly value) => value.ToString("d MMMM yyyy", Tr);
    public static string DateTime(DateTime value) => value.ToLocalTime().ToString("dd.MM.yyyy HH:mm", Tr);
    public static string DateTime(DateTime? value) => value is { } v ? DateTime(v) : "—";

    /// <summary>Dekanlık Yönetimi: dönem, bölüm, bölüm başkanı, optik şablon, kayıtlar.</summary>
    public static bool IsDean(this ClaimsPrincipal user) => user.IsInRole(nameof(UserRoles.Dean));

    /// <summary>Bölüm Başkanlığı: ders tanımlama, öğretim elemanı atama.</summary>
    public static bool IsDepartmentHead(this ClaimsPrincipal user) => user.IsInRole(nameof(UserRoles.DepartmentHead));

    /// <summary>Hesap ve şifre işleri.</summary>
    public static bool IsAccountManager(this ClaimsPrincipal user) => user.IsDean() || user.IsDepartmentHead();

    private static readonly HashSet<string> TitleWords =
        ["PROF", "PROF.", "DOÇ", "DOÇ.", "DR", "DR.", "ÖĞR", "ÖĞR.", "ÜYESİ", "GÖR", "GÖR.", "ARŞ", "ARŞ.", "ÖĞRETİM", "UZM", "UZM.", "OKT", "OKT."];

    /// <summary>Ad soyadın baş harfleri (unvanlar atlanır): "Dr. Öğr. Üyesi Sude Deniz" → "SD".</summary>
    public static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !TitleWords.Contains(w.ToUpper(Tr)) && char.IsLetter(w[0]))
            .ToList();
        if (words.Count == 0)
            return "?";
        var first = words[0][0].ToString();
        return (words.Count > 1 ? first + words[^1][0] : first).ToUpper(Tr);
    }

    /// <summary>Harf notunun rengi: geçer harfler yeşil/mavi, koşullu turuncu, kalan kırmızı.</summary>
    public static string LetterCss(string? letter) => letter switch
    {
        "AA" or "BA" => "letter-a",
        "BB" or "CB" or "CC" => "letter-b",
        "DC" or "DD" => "letter-c",
        null or "" => "letter-none",
        _ => "letter-f"
    };

    public static string DisplayName(this ClaimsPrincipal user) => user.FindFirst(Claims.Name)?.Value ?? user.FindFirst(Claims.Email)?.Value ?? "";
}
