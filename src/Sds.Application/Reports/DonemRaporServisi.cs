using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <summary>
/// Dönem değerlendirmesi, dersin değerlendirme planına göre (<see cref="AssessmentPlan"/>).
/// Final ve bütünlemede en son yapılan sınav; vize, proje, ödev, uygulama ve kısa sınavda o türdeki bütün sınavların
/// eşit ağırlıklı ortalaması (plandaki adede göre) kullanılır. Bütünleme yalnızca finalin yerine sayılır.
/// Puanlar sınavın toplam puanından 100'e ölçeklenir.
/// </summary>
public class DonemRaporServisi(IUygulamaDbBaglami db, DersKapsami kapsam, NotKurallariServisi kurallar, RaporServisi raporlar)
{
    public async Task<DonemRaporDto> KurAsync(Guid dersId, CancellationToken ct) =>
        await HedefIcinKurAsync(await kapsam.GorunurDerslerAsync(ct), dersId, ct);

    /// <summary>
    /// 5.3 Toplu raporda (dönem Word/Excel) öğrenci kimliği gizlenir: numara ve ad yerine "Ö-001", "Öğrenci 1"
    /// (başarı notuna göre sıralı). Değerler değişmez.
    /// </summary>
    public static DonemRaporDto Anonimlestir(DonemRaporDto rapor) => rapor with
    {
        Ogrenciler = rapor.Ogrenciler.OrderByDescending(s => s.Agirlikli).ThenBy(s => s.OgrenciNo)
            .Select((s, i) => s with { OgrenciId = Guid.Empty, OgrenciNo = RaporServisi.AnonimNo(i), TamAd = RaporServisi.AnonimAd(i) })
            .ToList()
    };

    /// <summary>Yetki denetimi çağırana aittir: <paramref name="courses"/> hangi derslerin okunabileceğini belirler.</summary>
    internal async Task<DonemRaporDto> HedefIcinKurAsync(IQueryable<Core.Entities.Ders> dersler, Guid dersId, CancellationToken ct)
    {
        var ders = await dersler.Where(c => c.Id == dersId)
                .Select(c => new
                {
                    c.Id, c.Kod, c.Ad, AkademikYil = c.AkademikDonem.Yil, Donem = c.AkademikDonem.Sezon, c.VizeAgirligi, c.DegerlendirmePlani,
                    Bolum = c.Bolum.Ad, Fakulte = c.Bolum.Fakulte.Ad
                })
                .FirstOrDefaultAsync(ct)
            ?? throw new BulunamadiHatasi("Ders bulunamadı.");
        var politika = await kurallar.DersIcinAsync(dersId, ct); // dönemin not kuralları sürümü

        var plan = DegerlendirmePlani.Oku(ders.DegerlendirmePlani, ders.VizeAgirligi);
        var tumSinavlar = await db.Sinavlar.AsNoTracking()
            .Where(e => e.DersId == dersId)
            .OrderByDescending(e => e.SinavTarihi).ThenByDescending(e => e.OlusturmaZamani)
            .ToListAsync(ct);
        // Tür → kullanılan sınavlar. Final ve bütünlemede en son yapılan; diğer türlerde hepsi (eşit ağırlıkla ortalanır).
        var sinavlar = tumSinavlar.GroupBy(e => e.Tur).ToDictionary(g => g.Key,
            g => g.Key is SinavTuru.Final or SinavTuru.Butunleme ? g.Take(1).ToList() : g.Reverse().ToList());
        var sayilar = plan.ToDictionary(c => c.Tur, c => c.Sayi);
        var idler = sinavlar.Values.SelectMany(e => e).Select(e => e.Id).ToList();

        var sonuclar = await db.SinavSonuclari.AsNoTracking()
            .Where(r => idler.Contains(r.SinavId))
            .Select(r => new { r.SinavId, r.OgrenciId, r.Ogrenci.OgrenciNo, r.Ogrenci.TamAd, r.Katilim, Puan = r.FinalPuani ?? r.HamPuan })
            .ToListAsync(ct);

        // 100 üzerinden bileşen puanı; o türün hiçbir sınavına girmediyse null. Aynı türden birden çok sınav eşit
        // ağırlıkla ortalanır: bölen max(plandaki adet, yapılan sınav); girmediği ya da henüz yapılmamış sınav 0 sayılır.
        Dictionary<Guid, decimal?> PuanlariGetir(SinavTuru tur)
        {
            if (!sinavlar.TryGetValue(tur, out var listeleme))
                return [];
            var bolen = Math.Max(sayilar.GetValueOrDefault(tur, 1), listeleme.Count);
            decimal? Olcekli(Guid sinavId, decimal enFazla, Guid ogrenci) =>
                sonuclar.FirstOrDefault(r => r.SinavId == sinavId && r.OgrenciId == ogrenci) is { Katilim: KatilimDurumu.Katildi, Puan: { } s }
                    ? decimal.Round(enFazla == 100 ? s : s * 100 / enFazla, 2)
                    : null;
            return sonuclar.Where(r => listeleme.Any(e => e.Id == r.SinavId)).Select(r => r.OgrenciId).Distinct()
                .ToDictionary(id => id, id =>
                {
                    var her = listeleme.Select(e => Olcekli(e.Id, e.EnFazlaPuan, id)).ToList();
                    return her.All(x => x is null) ? null : (decimal?)decimal.Round(her.Sum(x => x ?? 0) / bolen, 2);
                });
        }

        var turler = plan.Select(p => p.Tur).Append(SinavTuru.Butunleme).Distinct().ToList();
        var tureGorePuanlar = turler.ToDictionary(t => t, PuanlariGetir);
        var vizeler = tureGorePuanlar.GetValueOrDefault(SinavTuru.Vize) ?? [];
        var finaller = tureGorePuanlar.GetValueOrDefault(SinavTuru.Final) ?? [];
        var butunlemeler = tureGorePuanlar[SinavTuru.Butunleme];
        var vizeAgirligi = DegerlendirmePlani.VizeAgirligi(plan);
        var digerTurler = plan.Select(p => p.Tur).Where(t => t is not (SinavTuru.Vize or SinavTuru.Final)).ToList();

        // Devamsızlık / imza eksikliği işaretli öğrenci notundan bağımsız olarak en düşük harfi alır.
        var basarisizliklar = await db.DersOgrenciBasarisizliklari.AsNoTracking().Where(f => f.DersId == dersId)
            .ToDictionaryAsync(f => f.OgrenciId, f => new { f.Cesit, f.Not }, ct);

        var ogrenciler = sonuclar.GroupBy(r => r.OgrenciId)
            .Select(g => g.First())
            .OrderBy(s => s.OgrenciNo)
            .Select(s =>
            {
                var vize = vizeler.GetValueOrDefault(s.OgrenciId);
                var fin = finaller.GetValueOrDefault(s.OgrenciId);
                var mak = butunlemeler.GetValueOrDefault(s.OgrenciId);
                var (kullanilan, _, agirlikli, harf, not) = DonemNotu.Hesapla(plan,
                    tureGorePuanlar.ToDictionary(kv => kv.Key, kv => kv.Value.GetValueOrDefault(s.OgrenciId)), politika);
                var digerleri = digerTurler.ToDictionary(t => t.ToString(), t => tureGorePuanlar[t].GetValueOrDefault(s.OgrenciId));
                string? basarisizmaCesiti = null;
                if (basarisizliklar.TryGetValue(s.OgrenciId, out var basarisizma))
                {
                    basarisizmaCesiti = basarisizma.Cesit.ToString();
                    harf = politika.Araliklar[^1].Harf;
                    not = Courses.DersBasarisizlikServisi.CesitMetni(basarisizma.Cesit) + (basarisizma.Cesit == DersKalmaTuru.EksikImza ? "; dersten kaldı." : ".")
                           + (basarisizma.Not is { } fn ? $" ({fn})" : "");
                }

                return new DonemOgrenciDto(s.OgrenciId, s.OgrenciNo, s.TamAd,
                    vize, vize is { } m ? politika.Harf(m) : null,
                    fin, fin is { } f ? politika.Harf(f) : null,
                    mak, mak is { } k ? politika.Harf(k) : null,
                    kullanilan, agirlikli, harf, basarisizmaCesiti is null && politika.GecenHarfMi(harf), not, digerleri, basarisizmaCesiti);
            })
            .ToList();

        var sinavIstatistikleri = new List<DonemSinavDto>();
        var ciktilar = new List<DonemCiktiDto>();
        foreach (var (tur, sinav) in DegerlendirmePlani.Bilesenler.Append(SinavTuru.Butunleme)
                     .SelectMany(t => sinavlar.GetValueOrDefault(t, []).AsEnumerable().Reverse().Select(e => (t, e))))
        {
            var satirlar = sonuclar.Where(r => r.SinavId == sinav.Id).ToList();
            var puanlar = satirlar.Where(r => r.Katilim == KatilimDurumu.Katildi && r.Puan is not null)
                .Select(r => r.Puan!.Value).ToList();
            var (ortalama, enAz, enFazla, medyan, stdSapma) = Istatistikler(puanlar);
            var esik = sinav.EnFazlaPuan * politika.GecenPuan / 100;
            sinavIstatistikleri.Add(new DonemSinavDto(sinav.Id, tur.ToString(), sinav.Ad, sinav.SinavTarihi, sinav.Bicim.ToString(),
                sinav.EnFazlaPuan, puanlar.Count, satirlar.Count - puanlar.Count, ortalama, enAz, enFazla, medyan, stdSapma,
                Yuzde(puanlar.Count(s => s >= esik), puanlar.Count)));

            var rapor = await raporlar.HedefIcinKurAsync(sinav, ct);
            ciktilar.AddRange(rapor.Ciktilar.Select(o => new DonemCiktiDto(tur.ToString(), o.Kod, o.Aciklama, o.BasariOrani, o.Duzey)));
        }

        var agirlikliPuanlar = ogrenciler.Select(s => s.Agirlikli).ToList();
        var (wOrtalamasi, wEnAz, wEnFazla, wMedyani, wStdSapmasi) = Istatistikler(agirlikliPuanlar);
        var gecen = ogrenciler.Count(s => s.Gecen);
        var ozet = new DonemOzetDto(ogrenciler.Count, wOrtalamasi, wEnAz, wEnFazla, wMedyani, wStdSapmasi,
            gecen, ogrenciler.Count - gecen, Yuzde(gecen, ogrenciler.Count), politika.EnAzFinalPuani);

        var harfler = politika.Araliklar.Select(b => new HarfSayiDto(b.Harf, ogrenciler.Count(s => s.Harf == b.Harf))).ToList();
        var histogram = Enumerable.Range(0, 10).Select(i => new HistogramKutuDto(i * 10, i == 9 ? 100 : (i + 1) * 10,
            agirlikliPuanlar.Count(s => s >= i * 10 && (i == 9 ? s <= 100 : s < (i + 1) * 10)))).ToList();

        var uyarilar = new List<string>();
        foreach (var c in plan.Where(c => !sinavlar.ContainsKey(c.Tur)))
            uyarilar.Add(c.Tur == SinavTuru.Final
                ? "Derste final sınavı yok; harf notları kesinleşmedi."
                : $"Planda %{c.Agirlik} ağırlıklı {Ui(c.Tur)} bileşeni için sınav yok; puanı 0 sayıldı.");
        foreach (var c in plan.Where(c => sinavlar.TryGetValue(c.Tur, out var l) && c.Tur != SinavTuru.Final && l.Count != c.Sayi))
            uyarilar.Add(sinavlar[c.Tur].Count < c.Sayi
                ? $"Planda {c.Sayi} {Ui(c.Tur)} var, {sinavlar[c.Tur].Count} sınav girildi; girilmeyen {c.Sayi - sinavlar[c.Tur].Count} sınav 0 sayıldı."
                : $"Planda {c.Sayi} {Ui(c.Tur)} var, {sinavlar[c.Tur].Count} sınav girildi; hepsinin eşit ağırlıklı ortalaması alındı.");
        if (tumSinavlar.Count(e => e.Tur == SinavTuru.Final) > 1)
            uyarilar.Add("Birden fazla final sınavı var; en son yapılanı kullanıldı.");
        if (tumSinavlar.Count(e => e.Tur == SinavTuru.Butunleme) > 1)
            uyarilar.Add("Birden fazla bütünleme sınavı var; en son yapılanı kullanıldı.");
        foreach (var t in sinavlar.Keys.Where(t => t != SinavTuru.Butunleme && plan.All(c => c.Tur != t)))
            uyarilar.Add($"{Ui(t)} bileşeni değerlendirme planında yok; dönem notuna katılmadı.");
        if (ogrenciler.Count == 0)
            uyarilar.Add("Henüz sonuç yok.");
        if (basarisizliklar.Count > 0)
            uyarilar.Add($"{basarisizliklar.Count} öğrenci devamsızlık/imza eksikliği nedeniyle kaldı olarak işaretli.");

        return new DonemRaporDto(
            new DonemDersDto(ders.Id, ders.Kod, ders.Ad, ders.AkademikYil, ders.Donem.ToString(),
                ders.Bolum, ders.Fakulte, vizeAgirligi, plan.FirstOrDefault(c => c.Tur == SinavTuru.Final)?.Agirlik ?? 0,
                plan.Select(c => new PlanOgeDto(c.Tur.ToString(), c.Agirlik, c.Sayi)).ToList()),
            sinavIstatistikleri, ozet, ogrenciler, harfler, histogram, ciktilar, uyarilar, politika.Surum);
    }

    private static (decimal Ortalama, decimal EnAz, decimal EnFazla, decimal Medyan, decimal StdSapmaDev) Istatistikler(List<decimal> degerler)
    {
        if (degerler.Count == 0)
            return (0, 0, 0, 0, 0);
        var sirali = degerler.Order().ToList();
        var ortalama = sirali.Average();
        var medyan = sirali.Count % 2 == 1 ? sirali[sirali.Count / 2] : (sirali[sirali.Count / 2 - 1] + sirali[sirali.Count / 2]) / 2;
        var stdSapma = (decimal)Math.Sqrt(sirali.Average(v => Math.Pow((double)(v - ortalama), 2)));
        return (decimal.Round(ortalama, 2), sirali[0], sirali[^1], decimal.Round(medyan, 2), decimal.Round(stdSapma, 2));
    }

    private static string Ui(SinavTuru t) => t switch
    {
        SinavTuru.Vize => "vize", SinavTuru.Final => "final", SinavTuru.Butunleme => "bütünleme", SinavTuru.Proje => "proje",
        SinavTuru.Odev => "ödev", SinavTuru.Uygulama => "uygulama", SinavTuru.KisaSinav => "kısa sınav", _ => t.ToString()
    };

    private static decimal Yuzde(int parca, int toplam) => toplam == 0 ? 0 : decimal.Round(parca * 100m / toplam, 1);
}
