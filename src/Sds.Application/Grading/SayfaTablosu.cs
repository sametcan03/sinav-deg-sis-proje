using System.Globalization;
using System.Text;
using Sds.Application.Abstractions;
using Sds.Application.Common;

namespace Sds.Application.Grading;

/// <summary>
/// Excel'den okunan satırlarda başlık satırını bulur ve sütunlara adıyla erişir. Başlıklar büyük/küçük harf,
/// Türkçe karakter, boşluk ve noktalama farkı gözetmeden eşleşir (ör. "Öğrenci No" = "OGRENCINO").
/// </summary>
public class SayfaTablosu
{
    public const long EnFazlaDosyaBaytlari = 5 * 1024 * 1024;
    private const int EnFazlaSatirlar = 5000;
    private const int UstBilgiAramaSatirlari = 20;

    private readonly IReadOnlyList<IReadOnlyList<string>> _satirlar;
    private readonly Dictionary<string, int> _sutunlar;
    private readonly int _ustBilgiSatiri;

    private SayfaTablosu(IReadOnlyList<IReadOnlyList<string>> satirlar, int ustBilgiSatiri)
    {
        _satirlar = satirlar;
        _ustBilgiSatiri = ustBilgiSatiri;
        _sutunlar = new Dictionary<string, int>();
        for (var i = 0; i < satirlar[ustBilgiSatiri].Count; i++)
            _sutunlar.TryAdd(Normallestir(satirlar[ustBilgiSatiri][i]), i);
    }

    /// <summary>Başlık satırı: <paramref name="zorunluTakmaAdlar"/> gruplarının her birinden bir başlık içeren ilk satır.</summary>
    public static SayfaTablosu Oku(ITabloOkuyucusu okuyucu, string dosyaAdi, byte[] veri, params string[][] zorunluTakmaAdlar)
    {
        if (veri.Length == 0)
            throw new HataliIstekHatasi("Dosya boş.");
        if (veri.Length > EnFazlaDosyaBaytlari)
            throw new HataliIstekHatasi($"Dosya en fazla {EnFazlaDosyaBaytlari / 1024 / 1024} MB olabilir.");

        IReadOnlyList<IReadOnlyList<string>> satirlar;
        try
        {
            satirlar = okuyucu.SatirlarOku(dosyaAdi, veri);
        }
        catch (InvalidDataException ex)
        {
            throw new HataliIstekHatasi(ex.Message);
        }
        if (satirlar.Count > EnFazlaSatirlar)
            throw new HataliIstekHatasi($"Dosya en fazla {EnFazlaSatirlar} satır içerebilir.");

        for (var r = 0; r < Math.Min(satirlar.Count, UstBilgiAramaSatirlari); r++)
        {
            var basliklar = satirlar[r].Select(Normallestir).ToHashSet();
            if (zorunluTakmaAdlar.All(grup => grup.Any(a => basliklar.Contains(Normallestir(a)))))
                return new SayfaTablosu(satirlar, r);
        }
        throw new HataliIstekHatasi(
            $"Başlık satırı bulunamadı. Dosyada şu sütunlar olmalı: {string.Join(", ", zorunluTakmaAdlar.Select(g => g[0]))}.");
    }

    /// <summary>Başlık satırından sonraki, tamamen boş olmayan satırlar (1'den başlayan Excel satır numarasıyla).</summary>
    public IEnumerable<(int SatirNumarasi, IReadOnlyList<string> Hucreler)> VeriSatirlari() =>
        _satirlar.Skip(_ustBilgiSatiri + 1)
            .Select((hucreler, i) => (SatirNumarasi: _ustBilgiSatiri + i + 2, Hucreler: hucreler))
            .Where(r => r.Hucreler.Any(c => !string.IsNullOrWhiteSpace(c)));

    /// <summary>Takma adlardan biriyle eşleşen ilk sütunun sırası; yoksa null.</summary>
    public int? Sutun(params string[] takmaAdlar) =>
        takmaAdlar.Select(a => _sutunlar.TryGetValue(Normallestir(a), out var i) ? i : (int?)null).FirstOrDefault(i => i is not null);

    public static string Hucre(IReadOnlyList<string> hucreler, int? sutun) =>
        sutun is { } c && c < hucreler.Count ? hucreler[c].Trim() : string.Empty;

    /// <summary>"85", "85,5", "85.5" biçimlerini okur; boşsa null.</summary>
    public static bool DeneAyristirPuan(string metin, out decimal? value)
    {
        value = null;
        metin = metin.Trim();
        if (metin.Length == 0)
            return true;
        if (decimal.TryParse(metin.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v))
        {
            value = v;
            return true;
        }
        return false;
    }

    /// <summary>Başlık karşılaştırması için: büyük harf, Türkçe karakterler sadeleşir, harf/rakam dışı atılır.</summary>
    public static string Normallestir(string metin)
    {
        var sb = new StringBuilder(metin.Length);
        foreach (var ch in metin.Trim())
        {
            var c = ch switch
            {
                'ı' or 'I' or 'i' or 'İ' => 'I',
                'ğ' or 'Ğ' => 'G',
                'ü' or 'Ü' => 'U',
                'ş' or 'Ş' => 'S',
                'ö' or 'Ö' => 'O',
                'ç' or 'Ç' => 'C',
                _ => char.ToUpperInvariant(ch)
            };
            if (char.IsLetterOrDigit(c))
                sb.Append(c);
        }
        return sb.ToString();
    }
}
