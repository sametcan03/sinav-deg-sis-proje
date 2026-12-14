using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;

namespace Sds.Application.Grading;

/// <summary>
/// §9 Kitapçıklar arası şık eşleştirmesi: öğrencinin kendi kitapçığında işaretlediği şıkkı asıl (A kitapçığı)
/// sorudaki şıkka çevirir. Şık dağılımı, en çok seçilen yanlış şık ve örnek kâğıtlar böylece kitapçıklar arasında
/// doğru toplanır. Puanlama etkilenmez (her kitapçık kendi anahtarıyla puanlanır).
/// </summary>
public sealed class SecenekCevirisi
{
    private readonly Dictionary<(string Kitapcik, int SoruNo), string> _siralar;

    private SecenekCevirisi(Dictionary<(string, int), string> siralar) => _siralar = siralar;

    public bool BosMu => _siralar.Count == 0;

    public static async Task<SecenekCevirisi> YukleAsync(IUygulamaDbBaglami db, Guid sinavId, CancellationToken ct) =>
        new((await db.KitapcikSoruHaritalari.AsNoTracking()
                .Where(m => m.SinavId == sinavId && m.SecenekSirasi != null)
                .Select(m => new { m.Kitapcik, m.SoruNumarasi, m.SecenekSirasi })
                .ToListAsync(ct))
            .ToDictionary(m => (m.Kitapcik, m.SoruNumarasi), m => m.SecenekSirasi!));

    /// <summary>Kitapçıktaki işaret(ler)i asıl şıklara çevirir ("A" → "C"; çoklu işaret harf harf, sıralı).</summary>
    public string? Cevir(string? kitapcik, int soruNo, string? verilen)
    {
        if (verilen is null || kitapcik is null || !_siralar.TryGetValue((kitapcik, soruNo), out var sira))
            return verilen;
        var harfler = verilen.Select(h => h - 'A' is var i && i >= 0 && i < sira.Length ? sira[i] : h).ToArray();
        return new string(harfler.Length > 1 ? harfler.Order().ToArray() : harfler);
    }
}
