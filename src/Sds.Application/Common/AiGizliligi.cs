using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;

namespace Sds.Application.Common;

/// <summary>
/// 4.3 Kimliksizleştirme: yapay zekâya giden metinden kişisel veri çıkarılır. Sınavın öğrencilerinin numarası ve
/// adı soyadı, e-posta adresleri, 11 haneli kimlik numarası ve 9 haneden uzun numara dizileri yer tutucuyla değiştirilir.
/// Yapay zekâya giden her istek (eşleştirme, anahtar ayrıştırma, rapor yorumu) bundan geçer.
/// </summary>
public static partial class AiGizliligi
{
    public const string OgrenciNoMaskeleme = "[ÖĞRENCİ-NO]";
    public const string AdMaskelemesi = "[ÖĞRENCİ]";
    public const string EpostaMaskelemesi = "[E-POSTA]";
    public const string IdMaskelemesi = "[KİMLİK-NO]";

    public static async Task<List<(string No, string Ad)>> OgrencilerAsync(IUygulamaDbBaglami db, Guid sinavId, CancellationToken ct)
    {
        var sonuclardan = db.SinavSonuclari.Where(r => r.SinavId == sinavId).Select(r => new { r.Ogrenci.OgrenciNo, r.Ogrenci.TamAd });
        var listeden = db.SinavOgrencileri.Where(s => s.SinavId == sinavId).Select(s => new { s.Ogrenci.OgrenciNo, s.Ogrenci.TamAd });
        var optiktan = db.OptikKayitlar.Where(r => r.SinavId == sinavId)
            .Select(r => new { OgrenciNo = r.HamOgrenciNo, TamAd = r.HamTamAd });
        return (await sonuclardan.ToListAsync(ct)).Concat(await listeden.ToListAsync(ct)).Concat(await optiktan.ToListAsync(ct))
            .Select(s => (s.OgrenciNo.Trim(), s.TamAd.Trim())).Distinct().ToList();
    }

    public static string Karart(string? metin, IEnumerable<(string No, string Ad)> ogrenciler)
    {
        if (string.IsNullOrEmpty(metin))
            return metin ?? "";
        var sonuc = metin;
        // Uzun adlar önce (ör. "Ali Can Yılmaz", "Ali Can"dan önce).
        foreach (var (no, ad) in ogrenciler.OrderByDescending(s => s.Ad.Length))
        {
            if (no.Length >= 3)
                sonuc = sonuc.Replace(no, OgrenciNoMaskeleme, StringComparison.Ordinal);
            if (ad.Length >= 3 && ad.Contains(' '))
                sonuc = AdDeseni(ad).Replace(sonuc, AdMaskelemesi);
        }
        // Listede olmayan öğrenci: kâğıttaki "Ad Soyad: ..." / "İsim: ..." alanının değeri gizlenir.
        sonuc = EtiketliAdDeseni().Replace(sonuc, m => m.Groups["label"].Value + AdMaskelemesi);
        sonuc = EpostaDeseni().Replace(sonuc, EpostaMaskelemesi);
        sonuc = IdDeseni().Replace(sonuc, IdMaskelemesi);
        sonuc = UzunNumaraDeseni().Replace(sonuc, OgrenciNoMaskeleme);
        return sonuc;
    }

    /// <summary>Metinde öğrenciye ait bir kişisel veri kaldı mı (testler ve son denetim için).</summary>
    public static bool KisiselVeriIcerir(string metin, IEnumerable<(string No, string Ad)> ogrenciler) =>
        ogrenciler.Any(s => (s.No.Length >= 3 && metin.Contains(s.No, StringComparison.Ordinal))
                          || (s.Ad.Length >= 3 && s.Ad.Contains(' ') && AdDeseni(s.Ad).IsMatch(metin)))
        || EpostaDeseni().IsMatch(metin) || IdDeseni().IsMatch(metin) || UzunNumaraDeseni().IsMatch(metin)
        || EtiketliAdDeseni().IsMatch(metin);

    private static readonly System.Globalization.CultureInfo Tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Ad soyad deseni: büyük/küçük harf (Türkçe İ/ı dahil) ve kelime arası boşluk farkı gözetilmez.</summary>
    private static Regex AdDeseni(string ad)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var kelime in ad.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (sb.Length > 0)
                sb.Append(@"\s+");
            foreach (var c in kelime)
            {
                var varyantlar = new[] { c, char.ToUpper(c, Tr), char.ToLower(c, Tr), char.ToUpperInvariant(c), char.ToLowerInvariant(c) }
                    .Distinct().Select(v => Regex.Escape(v.ToString()));
                sb.Append('[').Append(string.Concat(varyantlar)).Append(']');
            }
        }
        return new Regex(sb.ToString());
    }

    public static AiIstegi Karart(AiIstegi istek, IEnumerable<(string No, string Ad)> ogrenciler)
    {
        var listeleme = ogrenciler.ToList();
        return istek with { SistemIstemi = Karart(istek.SistemIstemi, listeleme), KullaniciIstemi = Karart(istek.KullaniciIstemi, listeleme) };
    }

    /// <summary>"Ad Soyad:", "Adı Soyadı:", "Öğrenci Adı:", "İsim:" etiketinden sonra en çok dört kelime (tek boşlukla).</summary>
    [GeneratedRegex(@"(?<label>(?:ad[ıi]?\s*(?:ve\s*)?soyad[ıi]?|öğrenci(?:nin)?\s+ad[ıi](?:\s*soyad[ıi])?|[iİ]sim)[ \t]*:[ \t]*)(?<name>\p{L}+(?:\x20\p{L}+){0,3})(?!\p{L}|[ \t]*:)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EtiketliAdDeseni();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+")]
    private static partial Regex EpostaDeseni();

    [GeneratedRegex(@"(?<!\d)[1-9]\d{10}(?!\d)")]
    private static partial Regex IdDeseni();

    [GeneratedRegex(@"(?<!\d)\d{9,10}(?!\d)")]
    private static partial Regex UzunNumaraDeseni();
}
