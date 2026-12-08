using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;

namespace Sds.Application.Common;

/// <summary>
/// 4.3 Kimliksizleştirme: yapay zekâya giden metinden kişisel veri çıkarılır. Sınavın öğrencilerinin numarası ve
/// adı soyadı, e-posta adresleri, 11 haneli kimlik numarası ve 9 haneden uzun numara dizileri yer tutucuyla değiştirilir.
/// Yapay zekâya giden her istek (eşleştirme, anahtar ayrıştırma, rapor yorumu) bundan geçer.
/// </summary>
public static partial class AiPrivacy
{
    public const string StudentNoMask = "[ÖĞRENCİ-NO]";
    public const string NameMask = "[ÖĞRENCİ]";
    public const string EmailMask = "[E-POSTA]";
    public const string IdMask = "[KİMLİK-NO]";

    public static async Task<List<(string No, string Name)>> StudentsAsync(IAppDbContext db, Guid examId, CancellationToken ct)
    {
        var fromResults = db.ExamResults.Where(r => r.ExamId == examId).Select(r => new { r.Student.StudentNo, r.Student.FullName });
        var fromRoster = db.ExamStudents.Where(s => s.ExamId == examId).Select(s => new { s.Student.StudentNo, s.Student.FullName });
        var fromOptical = db.OpticalRecords.Where(r => r.ExamId == examId)
            .Select(r => new { StudentNo = r.RawStudentNo, FullName = r.RawFullName });
        return (await fromResults.ToListAsync(ct)).Concat(await fromRoster.ToListAsync(ct)).Concat(await fromOptical.ToListAsync(ct))
            .Select(s => (s.StudentNo.Trim(), s.FullName.Trim())).Distinct().ToList();
    }

    public static string Redact(string? text, IEnumerable<(string No, string Name)> students)
    {
        if (string.IsNullOrEmpty(text))
            return text ?? "";
        var result = text;
        // Uzun adlar önce (ör. "Ali Can Yılmaz", "Ali Can"dan önce).
        foreach (var (no, name) in students.OrderByDescending(s => s.Name.Length))
        {
            if (no.Length >= 3)
                result = result.Replace(no, StudentNoMask, StringComparison.Ordinal);
            if (name.Length >= 3 && name.Contains(' '))
                result = NamePattern(name).Replace(result, NameMask);
        }
        // Listede olmayan öğrenci: kâğıttaki "Ad Soyad: ..." / "İsim: ..." alanının değeri gizlenir.
        result = LabeledNameRegex().Replace(result, m => m.Groups["label"].Value + NameMask);
        result = EmailRegex().Replace(result, EmailMask);
        result = IdRegex().Replace(result, IdMask);
        result = LongNumberRegex().Replace(result, StudentNoMask);
        return result;
    }

    /// <summary>Metinde öğrenciye ait bir kişisel veri kaldı mı (testler ve son denetim için).</summary>
    public static bool ContainsPersonalData(string text, IEnumerable<(string No, string Name)> students) =>
        students.Any(s => (s.No.Length >= 3 && text.Contains(s.No, StringComparison.Ordinal))
                          || (s.Name.Length >= 3 && s.Name.Contains(' ') && NamePattern(s.Name).IsMatch(text)))
        || EmailRegex().IsMatch(text) || IdRegex().IsMatch(text) || LongNumberRegex().IsMatch(text)
        || LabeledNameRegex().IsMatch(text);

    private static readonly System.Globalization.CultureInfo Tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Ad soyad deseni: büyük/küçük harf (Türkçe İ/ı dahil) ve kelime arası boşluk farkı gözetilmez.</summary>
    private static Regex NamePattern(string name)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var word in name.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (sb.Length > 0)
                sb.Append(@"\s+");
            foreach (var c in word)
            {
                var variants = new[] { c, char.ToUpper(c, Tr), char.ToLower(c, Tr), char.ToUpperInvariant(c), char.ToLowerInvariant(c) }
                    .Distinct().Select(v => Regex.Escape(v.ToString()));
                sb.Append('[').Append(string.Concat(variants)).Append(']');
            }
        }
        return new Regex(sb.ToString());
    }

    public static AiRequest Redact(AiRequest request, IEnumerable<(string No, string Name)> students)
    {
        var list = students.ToList();
        return request with { SystemPrompt = Redact(request.SystemPrompt, list), UserPrompt = Redact(request.UserPrompt, list) };
    }

    /// <summary>"Ad Soyad:", "Adı Soyadı:", "Öğrenci Adı:", "İsim:" etiketinden sonra en çok dört kelime (tek boşlukla).</summary>
    [GeneratedRegex(@"(?<label>(?:ad[ıi]?\s*(?:ve\s*)?soyad[ıi]?|öğrenci(?:nin)?\s+ad[ıi](?:\s*soyad[ıi])?|[iİ]sim)[ \t]*:[ \t]*)(?<name>\p{L}+(?:\x20\p{L}+){0,3})(?!\p{L}|[ \t]*:)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LabeledNameRegex();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"(?<!\d)[1-9]\d{10}(?!\d)")]
    private static partial Regex IdRegex();

    [GeneratedRegex(@"(?<!\d)\d{9,10}(?!\d)")]
    private static partial Regex LongNumberRegex();
}
