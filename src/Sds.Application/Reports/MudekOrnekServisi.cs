using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <param name="Numara">Soru numarası.</param>
/// <param name="Verilen">Çoktan seçmeli soruda işaretlenen seçenek; açık uçluda boş.</param>
/// <param name="Ciktilar">Sorunun ölçtüğü öğrenme çıktıları ("ÖÇ1, ÖÇ3").</param>
public record MudekSoruDto(int Numara, string? Verilen, decimal Puan, decimal EnYuksekPuan, string Ciktilar);

/// <param name="Cesit">EnIyi, Ortalama ya da EnKotu.</param>
public record MudekKagitDto(string Cesit, string Etiket, string OgrenciNo, string TamAd, decimal Puan, List<MudekSoruDto> Sorular);

public record SinavOrnekleriDto(Guid SinavId, string SinavAdi, string SinavTuru, int KatilanSayi, decimal? Ortalama, List<MudekKagitDto> Kagitlar);

public record MudekOrnekleriDto(Guid DersId, string DersKodu, string DersAdi, string Donem, List<SinavOrnekleriDto> Sinavlar);

/// <summary>
/// MÜDEK örnek kâğıtları: dersin her sınavı için en yüksek, ortalamaya en yakın ve en düşük puanlı öğrencinin kâğıdı
/// (soru bazında verilen cevap ve alınan puan). Akreditasyon dosyasına konacak örnekleri seçmeyi kolaylaştırır.
/// Öğrenci kimliği içerir; dersin içeriğini görebilen (öğretim elemanı, izinliyse bölüm başkanı) görür.
/// </summary>
public class MudekOrnekServisi(IUygulamaDbBaglami db, DersKapsami kapsam)
{
    public async Task<MudekOrnekleriDto> DersAsync(Guid dersId, CancellationToken ct)
    {
        var ders = await (await kapsam.GorunurDerslerAsync(ct)).Where(c => c.Id == dersId)
                       .Select(c => new { c.Id, c.Kod, c.Ad, c.AkademikDonem.Yil, c.AkademikDonem.Sezon })
                       .FirstOrDefaultAsync(ct)
                   ?? throw new BulunamadiHatasi("Ders bulunamadı.");

        var sinavlar = await db.Sinavlar.AsNoTracking().Where(e => e.DersId == dersId)
            .OrderBy(e => e.SinavTarihi).ThenBy(e => e.OlusturmaZamani)
            .Select(e => new { e.Id, e.Ad, e.Tur })
            .ToListAsync(ct);
        var sinavIdleri = sinavlar.Select(e => e.Id).ToList();

        var sonuclar = await db.SinavSonuclari.AsNoTracking()
            .Where(r => sinavIdleri.Contains(r.SinavId) && r.Katilim == KatilimDurumu.Katildi && (r.FinalPuani ?? r.HamPuan) != null)
            .Select(r => new { r.Id, r.SinavId, r.Ogrenci.OgrenciNo, r.Ogrenci.TamAd, Puan = (r.FinalPuani ?? r.HamPuan)!.Value })
            .ToListAsync(ct);

        // Sınav başına seçilen sonuçlar (en iyi, ortalamaya en yakın, en kötü; aynı öğrenci iki kez seçilmez).
        var secimler = new Dictionary<Guid, List<(string Cesit, Guid SonucId)>>();
        foreach (var g in sonuclar.GroupBy(r => r.SinavId))
        {
            var sirali = g.OrderByDescending(r => r.Puan).ThenBy(r => r.OgrenciNo, StringComparer.Ordinal).ToList();
            var ortalama = sirali.Average(r => r.Puan);
            var secilen = new List<(string, Guid)> { ("EnIyi", sirali[0].Id) };
            var orta = sirali.Skip(1).Take(Math.Max(0, sirali.Count - 2))
                .OrderBy(r => Math.Abs(r.Puan - ortalama)).ThenBy(r => r.OgrenciNo, StringComparer.Ordinal).FirstOrDefault();
            if (orta is not null)
                secilen.Add(("Ortalama", orta.Id));
            if (sirali.Count > 1)
                secilen.Add(("EnKotu", sirali[^1].Id));
            secimler[g.Key] = secilen;
        }

        var secilenIdler = secimler.Values.SelectMany(s => s.Select(x => x.SonucId)).ToList();
        var cevaplar = await db.SinavCevaplari.AsNoTracking()
            .Where(a => secilenIdler.Contains(a.SinavSonucId))
            .Select(a => new { a.SinavSonucId, a.SinavSoruId, a.VerilenSecenek, a.Puan })
            .ToListAsync(ct);
        var sorular = await db.SinavSorulari.AsNoTracking()
            .Where(q => sinavIdleri.Contains(q.SinavId))
            .Select(q => new { q.Id, q.SinavId, q.Numara, q.EnYuksekPuan })
            .ToListAsync(ct);
        var soruIdleri = sorular.Select(q => q.Id).ToList();
        var ciktilar = (await db.SoruCiktilari.AsNoTracking()
                .Where(l => soruIdleri.Contains(l.SinavSoruId) && l.Durum == BaglantiDurumu.Onayli)
                .Select(l => new { l.SinavSoruId, l.OgrenmeCiktisi.Numara })
                .ToListAsync(ct))
            .GroupBy(l => l.SinavSoruId)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(l => l.Numara).Distinct().Order().Select(n => "ÖÇ" + n)));

        var sonucSozlugu = sonuclar.ToDictionary(r => r.Id);
        var sonucListesi = sinavlar.Select(e =>
        {
            var katilanlar = sonuclar.Where(r => r.SinavId == e.Id).ToList();
            var sinavSorulari = sorular.Where(q => q.SinavId == e.Id).OrderBy(q => q.Numara).ToList();
            var kagitlar = secimler.GetValueOrDefault(e.Id, []).Select(s =>
            {
                var r = sonucSozlugu[s.SonucId];
                var verilen = cevaplar.Where(a => a.SinavSonucId == r.Id).ToDictionary(a => a.SinavSoruId);
                var satirlar = sinavSorulari.Select(q =>
                {
                    verilen.TryGetValue(q.Id, out var a);
                    return new MudekSoruDto(q.Numara, a?.VerilenSecenek, a?.Puan ?? 0, q.EnYuksekPuan, ciktilar.GetValueOrDefault(q.Id, ""));
                }).ToList();
                return new MudekKagitDto(s.Cesit, Etiket(s.Cesit), r.OgrenciNo, r.TamAd, r.Puan, satirlar);
            }).ToList();
            return new SinavOrnekleriDto(e.Id, e.Ad, e.Tur.ToString(), katilanlar.Count,
                katilanlar.Count > 0 ? Math.Round(katilanlar.Average(r => r.Puan), 1) : null, kagitlar);
        }).ToList();

        return new MudekOrnekleriDto(ders.Id, ders.Kod, ders.Ad, $"{ders.Yil} {DersKapsami.SezonAdi(ders.Sezon)}", sonucListesi);
    }

    public static string Etiket(string cesit) => cesit switch
    {
        "EnIyi" => "En iyi kâğıt",
        "Ortalama" => "Ortalama kâğıt",
        _ => "En kötü kâğıt"
    };

    /// <summary>İndirilebilir belge: her sınav için üç kâğıdın soru bazında dökümü.</summary>
    public static RaporBelgesi Belge(RaporUstBilgiDto ustBilgi, MudekOrnekleriDto o)
    {
        var bolumler = new List<RaporKismi>();
        foreach (var s in o.Sinavlar)
        {
            var baslik = $"{s.SinavAdi} ({RaporBicimi.SinavTuru(s.SinavTuru)})";
            if (s.Kagitlar.Count == 0)
            {
                bolumler.Add(new RaporKismi(baslik, ["Bu sınavın sonucu yok."]));
                continue;
            }
            bolumler.Add(new RaporKismi(baslik,
                [$"Katılan öğrenci: {s.KatilanSayi}; ortalama: {RaporBicimi.N(s.Ortalama)}."],
                new RaporTablosu(["Kâğıt", "Öğrenci no", "Ad soyad", "Puan"],
                    s.Kagitlar.Select(k => new[] { k.Etiket, k.OgrenciNo, k.TamAd, RaporBicimi.N(k.Puan) }).ToList())));
            foreach (var k in s.Kagitlar)
                bolumler.Add(new RaporKismi($"{baslik} · {k.Etiket}: {k.OgrenciNo} {k.TamAd} ({RaporBicimi.N(k.Puan)})", [],
                    new RaporTablosu(["Soru", "Verilen cevap", "Puan", "En yüksek", "Öğrenme çıktısı"],
                        k.Sorular.Select(q => new[] { q.Numara.ToString(), q.Verilen ?? "—", RaporBicimi.N(q.Puan), RaporBicimi.N(q.EnYuksekPuan), q.Ciktilar }).ToList())));
        }
        return new RaporBelgesi($"{o.DersKodu} {o.DersAdi} · MÜDEK Örnek Kâğıtları", $"{o.DersKodu}_MUDEK_Ornek_Kagitlar", ustBilgi, bolumler);
    }
}
