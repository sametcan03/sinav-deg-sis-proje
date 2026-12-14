using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <param name="Numara">Soru numarası.</param>
/// <param name="Verilen">Çoktan seçmeli soruda işaretlenen seçenek; açık uçluda boş.</param>
/// <param name="Ciktilar">Sorunun ölçtüğü öğrenme çıktıları ("ÖÇ1, ÖÇ3").</param>
/// <param name="Sonuc">Doğru (tam puan), Kısmi, Yanlış (puan yok) ya da Boş (cevap yok, puan yok).</param>
public record MudekSoruDto(int Numara, string? Verilen, decimal Puan, decimal EnYuksekPuan, string Ciktilar, string Sonuc = "")
{
    // Puanlar bölünmüş ağırlıklardan gelir (100/6 = 16,6667 ile 16,667 gibi); tam puan 0,01 hassasiyetle karşılaştırılır.
    public static string SonucBul(string? verilen, decimal puan, decimal enYuksek, bool cevapVar) =>
        enYuksek > 0 && puan >= enYuksek - 0.01m ? "Dogru"
        : puan > 0 ? "Kismi"
        : !cevapVar || (verilen is not null && string.IsNullOrWhiteSpace(verilen)) ? "Bos" : "Yanlis";
}

/// <param name="Cesit">EnIyi (yüksek başarı), Ortalama (orta) ya da EnKotu (düşük başarı).</param>
/// <param name="Sira">Grup içindeki sıra (1'den).</param>
public record MudekKagitDto(string Cesit, string Etiket, string OgrenciNo, string TamAd, decimal Puan, List<MudekSoruDto> Sorular, int Sira = 1)
{
    public int DogruSayisi => Sorular.Count(q => q.Sonuc == "Dogru");
    public int YanlisSayisi => Sorular.Count(q => q.Sonuc == "Yanlis");
    public int KismiSayisi => Sorular.Count(q => q.Sonuc == "Kismi");
    public int BosSayisi => Sorular.Count(q => q.Sonuc == "Bos");
}

public record SinavOrnekleriDto(Guid SinavId, string SinavAdi, string SinavTuru, int KatilanSayi, decimal? Ortalama, List<MudekKagitDto> Kagitlar);

/// <param name="Yuksek">Yüksek başarı grubundan istenen öğrenci sayısı (yönerge §6: öğretim elemanı belirler).</param>
public record MudekOrnekleriDto(Guid DersId, string DersKodu, string DersAdi, string Donem, List<SinavOrnekleriDto> Sinavlar,
    int Yuksek = 1, int Orta = 1, int Dusuk = 1);

/// <summary>
/// MÜDEK örnek kâğıtları (yönerge §6): dersin her sınavı için yüksek, orta ve düşük başarı gruplarından öğretim elemanının
/// belirlediği sayıda öğrencinin kâğıdı — en yüksek puanlılar, ortalamaya en yakınlar ve en düşük puanlılar — soru bazında
/// verilen cevap, alınan puan ve doğru/yanlış bilgisiyle. Akreditasyon dosyasına konacak örnekleri seçmeyi kolaylaştırır.
/// Öğrenci kimliği içerir; dersin içeriğini görebilen (öğretim elemanı, izinliyse bölüm başkanı) görür.
/// </summary>
public class MudekOrnekServisi(IUygulamaDbBaglami db, DersKapsami kapsam)
{
    /// <summary>Bir gruptan istenebilecek en fazla öğrenci.</summary>
    public const int EnFazlaGrupSayisi = 20;

    public async Task<MudekOrnekleriDto> DersAsync(Guid dersId, CancellationToken ct, int yuksek = 1, int orta = 1, int dusuk = 1)
    {
        foreach (var (ad, n) in new[] { ("yuksek", yuksek), ("orta", orta), ("dusuk", dusuk) })
            if (n < 0 || n > EnFazlaGrupSayisi)
                throw new HataliIstekHatasi($"Her başarı grubundan 0 ile {EnFazlaGrupSayisi} arasında öğrenci seçilebilir.", ad);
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

        // Sınav başına seçilen sonuçlar: önce en yüksek puanlılar, sonra en düşükler, kalanlardan ortalamaya en yakınlar;
        // aynı öğrenci iki gruba girmez. Katılan az ise gruplar eksik kalır.
        var secimler = new Dictionary<Guid, List<(string Cesit, Guid SonucId, int Sira)>>();
        foreach (var g in sonuclar.GroupBy(r => r.SinavId))
        {
            var sirali = g.OrderByDescending(r => r.Puan).ThenBy(r => r.OgrenciNo, StringComparer.Ordinal).ToList();
            var ortalama = sirali.Average(r => r.Puan);
            var ust = sirali.Take(yuksek).ToList();
            var alt = sirali.Skip(ust.Count).Reverse().Take(dusuk).ToList();
            var kullanilan = ust.Concat(alt).Select(r => r.Id).ToHashSet();
            var ortaGrup = sirali.Where(r => !kullanilan.Contains(r.Id))
                .OrderBy(r => Math.Abs(r.Puan - ortalama)).ThenBy(r => r.OgrenciNo, StringComparer.Ordinal).Take(orta)
                .OrderByDescending(r => r.Puan).ThenBy(r => r.OgrenciNo, StringComparer.Ordinal).ToList();
            secimler[g.Key] =
            [
                .. ust.Select((r, i) => ("EnIyi", r.Id, i + 1)),
                .. ortaGrup.Select((r, i) => ("Ortalama", r.Id, i + 1)),
                .. alt.Select((r, i) => ("EnKotu", r.Id, i + 1))
            ];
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
                    var puan = a?.Puan ?? 0;
                    return new MudekSoruDto(q.Numara, a?.VerilenSecenek, puan, q.EnYuksekPuan, ciktilar.GetValueOrDefault(q.Id, ""),
                        MudekSoruDto.SonucBul(a?.VerilenSecenek, puan, q.EnYuksekPuan, a is not null));
                }).ToList();
                return new MudekKagitDto(s.Cesit, Etiket(s.Cesit, s.Sira), r.OgrenciNo, r.TamAd, r.Puan, satirlar, s.Sira);
            }).ToList();
            return new SinavOrnekleriDto(e.Id, e.Ad, e.Tur.ToString(), katilanlar.Count,
                katilanlar.Count > 0 ? Math.Round(katilanlar.Average(r => r.Puan), 1) : null, kagitlar);
        }).ToList();

        return new MudekOrnekleriDto(ders.Id, ders.Kod, ders.Ad, $"{ders.Yil} {DersKapsami.SezonAdi(ders.Sezon)}", sonucListesi,
            yuksek, orta, dusuk);
    }

    public static string GrupAdi(string cesit) => cesit switch
    {
        "EnIyi" => "Yüksek başarı",
        "Ortalama" => "Orta başarı",
        _ => "Düşük başarı"
    };

    public static string Etiket(string cesit, int sira = 1) => $"{GrupAdi(cesit)} {sira}";

    public static string SonucAdi(string sonuc) => sonuc switch
    {
        "Dogru" => "Doğru",
        "Kismi" => "Kısmi",
        "Bos" => "Boş",
        _ => "Yanlış"
    };

    /// <summary>İndirilebilir belge: her sınav için seçilen kâğıtların soru bazında dökümü.</summary>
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
                [$"Katılan öğrenci: {s.KatilanSayi}; ortalama: {RaporBicimi.N(s.Ortalama)}. Seçim: yüksek başarıdan {o.Yuksek}, orta başarıdan {o.Orta}, düşük başarıdan {o.Dusuk} öğrenci."],
                new RaporTablosu(["Kâğıt", "Öğrenci no", "Ad soyad", "Puan", "Doğru", "Yanlış", "Kısmi", "Boş"],
                    s.Kagitlar.Select(k => new[] { k.Etiket, k.OgrenciNo, k.TamAd, RaporBicimi.N(k.Puan),
                        k.DogruSayisi.ToString(), k.YanlisSayisi.ToString(), k.KismiSayisi.ToString(), k.BosSayisi.ToString() }).ToList())));
            foreach (var k in s.Kagitlar)
                bolumler.Add(new RaporKismi($"{baslik} · {k.Etiket}: {k.OgrenciNo} {k.TamAd} ({RaporBicimi.N(k.Puan)})", [],
                    new RaporTablosu(["Soru", "Verilen cevap", "Sonuç", "Puan", "En yüksek", "Öğrenme çıktısı"],
                        k.Sorular.Select(q => new[] { q.Numara.ToString(), q.Verilen ?? "—", SonucAdi(q.Sonuc), RaporBicimi.N(q.Puan), RaporBicimi.N(q.EnYuksekPuan), q.Ciktilar }).ToList())));
        }
        return new RaporBelgesi($"{o.DersKodu} {o.DersAdi} · MÜDEK Örnek Kâğıtları", $"{o.DersKodu}_MUDEK_Ornek_Kagitlar", ustBilgi, bolumler);
    }
}
