using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <param name="DogruOran">O sınavdaki doğru oranı (açık uçluda başarı oranı).</param>
public record SoruKullanimDto(Guid SinavId, string DonemEtiketi, string SinavAdi, int Numara, decimal DogruOran, int OgrenciSayisi);

/// <param name="Anahtar">Normalleştirilmiş metnin kısa özeti (aynı soruyu tanır).</param>
public record BankaSoruDto(string Anahtar, string Metin, string? Konu, List<string> CiktiKodlari, List<SoruKullanimDto> Kullanimlar,
    decimal? OrtalamaOrani);

public record SoruBankaDto(string DersKodu, string DersAdi, List<BankaSoruDto> Sorular);

/// <summary>
/// 7.4 Soru bankası: aynı bölümün aynı kodlu dersinin bütün dönemlerindeki sınav soruları (metni olanlar).
/// Aynı metin (büyük/küçük harf, boşluk ve noktalama farkı gözetilmez) tekrar kullanılmış sayılır; her kullanımın
/// doğru oranı ve geçmiş ortalaması gösterilir. Yalnız özet değerler; öğrenci bilgisi yoktur.
/// </summary>
public partial class SoruBankaServisi(IUygulamaDbBaglami db, DersKapsami kapsam, RaporServisi raporlar)
{
    public async Task<SoruBankaDto> BankaAsync(Guid dersId, CancellationToken ct)
    {
        var guncel = await GuncelAsync(dersId, ct);
        var ogeler = await KullanimlarAsync(guncel.Kod, guncel.BolumId, dersId, ct);
        return new SoruBankaDto(guncel.Kod, guncel.Ad, ogeler
            .OrderByDescending(i => i.Kullanimlar.Count).ThenBy(i => i.OrtalamaOrani ?? 101).ToList());
    }

    /// <summary>Sınavın sorularından önceki sınavlarda kullanılmış olanların geçmişi (soru numarası → önceki kullanımlar).</summary>
    public async Task<Dictionary<int, List<SoruKullanimDto>>> SinavGecmisiAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await db.Sinavlar.AsNoTracking().Where(e => e.Id == sinavId).Select(e => new { e.DersId }).FirstOrDefaultAsync(ct)
            ?? throw new BulunamadiHatasi("Sınav bulunamadı.");
        var guncel = await GuncelAsync(sinav.DersId, ct);
        var ogeler = await KullanimlarAsync(guncel.Kod, guncel.BolumId, sinav.DersId, ct);
        var sonuc = new Dictionary<int, List<SoruKullanimDto>>();
        foreach (var oge in ogeler.Where(i => i.Kullanimlar.Count > 1))
            foreach (var benim in oge.Kullanimlar.Where(u => u.SinavId == sinavId))
                sonuc[benim.Numara] = oge.Kullanimlar.Where(u => u.SinavId != sinavId).ToList();
        return sonuc;
    }

    public static string Normallestir(string metin) =>
        Bosluklar().Replace(Noktalama().Replace(metin.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")), " "), " ").Trim();

    private async Task<(string Kod, string Ad, Guid BolumId)> GuncelAsync(Guid dersId, CancellationToken ct)
    {
        var gorunur = await kapsam.GorunurDerslerAsync(ct);
        var c = await gorunur.Where(c => c.Id == dersId).Select(c => new { c.Kod, c.Ad, c.BolumId }).FirstOrDefaultAsync(ct)
            ?? throw new BulunamadiHatasi("Ders bulunamadı.");
        return (c.Kod, c.Ad, c.BolumId);
    }

    /// <param name="dersId">Bankayı açan ders. 7.4 Gizlilik: başka ders/şubenin taslak (sonuçları kesinleşmemiş, belki
    /// henüz yapılmamış) sınavının soruları gösterilmez; kendi dersinin taslakları gösterilir.</param>
    private async Task<List<BankaSoruDto>> KullanimlarAsync(string kod, Guid bolumId, Guid dersId, CancellationToken ct)
    {
        var sinavlar = await db.Sinavlar.AsNoTracking()
            .Where(e => e.Ders.Kod == kod && e.Ders.BolumId == bolumId
                && (e.DersId == dersId || e.Durum != SinavDurumu.Taslak))
            .Select(e => new { Sinav = e, e.Ders.AkademikDonem.Yil, e.Ders.AkademikDonem.Sezon })
            .ToListAsync(ct);
        var sinavIdler = sinavlar.Select(e => e.Sinav.Id).ToList();
        var sorular = await db.SinavSorulari.AsNoTracking()
            .Where(q => sinavIdler.Contains(q.SinavId) && q.Metin != null && q.Metin != "")
            .Select(q => new { q.SinavId, q.Numara, q.Metin, q.Konu })
            .ToListAsync(ct);

        // Sınav başına rapor bir kez hesaplanır (soru doğru oranı ve çıktı kodları).
        var istatistikler = new Dictionary<Guid, (Dictionary<int, (decimal Oran, List<string> Kodlar)> Q, int Ogrenciler, string Donem, string Ad)>();
        foreach (var e in sinavlar.Where(x => sorular.Any(q => q.SinavId == x.Sinav.Id)))
        {
            var rapor = await raporlar.HedefIcinKurAsync(e.Sinav, ct);
            var donem = $"{e.Yil} {(e.Sezon switch { Donem.Guz => "Güz", Donem.Bahar => "Bahar", _ => "Yaz" })}";
            istatistikler[e.Sinav.Id] = (rapor.Sorular.Where(q => !q.Iptal).ToDictionary(q => q.Numara, q => (q.DogruOran, q.CiktiKodlari)),
                rapor.Sinav.OgrenciSayisi, donem, e.Sinav.Ad);
        }

        return sorular.GroupBy(q => Normallestir(q.Metin!))
            .Select(g =>
            {
                var kullanimlar = g.Where(q => istatistikler.ContainsKey(q.SinavId) && istatistikler[q.SinavId].Q.ContainsKey(q.Numara))
                    .Select(q =>
                    {
                        var s = istatistikler[q.SinavId];
                        return new SoruKullanimDto(q.SinavId, s.Donem, s.Ad, q.Numara, s.Q[q.Numara].Oran, s.Ogrenciler);
                    })
                    .OrderBy(u => u.DonemEtiketi).ToList();
                var ogrencilerle = kullanimlar.Where(u => u.OgrenciSayisi > 0).ToList();
                var ilk = g.First();
                var kodlar = g.SelectMany(q => istatistikler.TryGetValue(q.SinavId, out var s) && s.Q.TryGetValue(q.Numara, out var x) ? x.Kodlar : [])
                    .Distinct().Order().ToList();
                return new BankaSoruDto(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(g.Key)))[..12], ilk.Metin!, g.Select(q => q.Konu).FirstOrDefault(t => t is not null),
                    kodlar, kullanimlar,
                    ogrencilerle.Count == 0 ? null
                        : decimal.Round(ogrencilerle.Sum(u => u.DogruOran * u.OgrenciSayisi) / ogrencilerle.Sum(u => u.OgrenciSayisi), 1));
            })
            .ToList();
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex Noktalama();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Bosluklar();
}
