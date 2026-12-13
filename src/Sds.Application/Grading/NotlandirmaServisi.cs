using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Grading;

/// <summary>Bir kitapçığın cevap anahtarı: sıraya göre doğru seçenekler ve her sıranın asıl soru numarası.</summary>
public record KitapcikAnahtari(string Kitapcik, string[] KonumaGoreDogru, int[] KonumdakiSoru)
{
    /// <summary>Asıl soru numarasına göre doğru seçenekler.</summary>
    public Dictionary<int, string> SoruyaGoreDogru() =>
        KonumdakiSoru.Select((q, i) => (q, KonumaGoreDogru[i])).ToDictionary(x => x.q, x => x.Item2);
}

/// <summary>
/// Optik kayıtları cevap anahtarıyla karşılaştırıp puanlar.
/// - Doğru: işaretlenen seçenek anahtardaki doğru seçenek(ler)den biri. Boş bırakılan soru boş sayılır;
///   çoklu ve tanınmayan işaret yanlış sayılır. Yanlışlar doğruyu götürmez.
/// - İptal edilen soru (anahtarda boş): dinamik dağıtımda puanı kalan sorulara bölünür; sabit puanlı sınavda herkese tam puan verilir.
/// - Kitapçık sırası farklıysa cevaplar asıl (A kitapçığı) soru numarasına çevrilerek kaydedilir.
/// - Sınıf listesinde olup sınava girmeyen öğrenci devamsız (puansız) sonuç alır.
/// - Düzeltilmiş puan = ham puan + ek puanlar (bonus, proje); 0 ile sınavın toplam puanı arasında tutulur.
/// </summary>
public class NotlandirmaServisi(IUygulamaDbBaglami db)
{
    public const string CokluIsaretleme = "*";
    public const string GecersizIsaretleme = "?";

    private static readonly EslestirmeDurumu[] EslesenDurumlar = [EslestirmeDurumu.OtomatikEslesen, EslestirmeDurumu.ElleEslesen];

    public static IEnumerable<string> Kitapciklar(Sinav sinav) =>
        Enumerable.Range(0, sinav.KitapcikSayisi).Select(i => ((char)('A' + i)).ToString());

    public async Task<Dictionary<string, KitapcikAnahtari>> AnahtarlarYukleAsync(Sinav sinav, CancellationToken ct)
    {
        var anahtarlar = await db.CevapAnahtarlari.AsNoTracking()
            .Where(k => k.SinavId == sinav.Id)
            .Select(k => new { k.Kitapcik, Ogeler = k.Ogeler.OrderBy(i => i.Konum).Select(i => i.DogruSecenekler).ToList() })
            .ToListAsync(ct);
        var haritalar = (await db.KitapcikSoruHaritalari.AsNoTracking()
                .Where(m => m.SinavId == sinav.Id)
                .ToListAsync(ct))
            .ToLookup(m => m.Kitapcik);

        return anahtarlar.ToDictionary(k => k.Kitapcik, k =>
        {
            var harita = haritalar[k.Kitapcik].ToDictionary(m => m.Konum, m => m.SoruNumarasi);
            var sira = Enumerable.Range(1, k.Ogeler.Count).Select(p => harita.GetValueOrDefault(p, p)).ToArray();
            return new KitapcikAnahtari(k.Kitapcik, k.Ogeler.ToArray(), sira);
        });
    }

    /// <summary>Herhangi bir kitapçığın anahtarında boş bırakılan (iptal edilen) asıl soru numaraları.</summary>
    public static HashSet<int> IptalSorular(IEnumerable<KitapcikAnahtari> anahtarlar) =>
        anahtarlar.SelectMany(k => k.KonumaGoreDogru
                .Select((c, i) => (c, q: k.KonumdakiSoru[i]))
                .Where(x => x.c.Length == 0)
                .Select(x => x.q))
            .ToHashSet();

    /// <summary>
    /// Sınavın sonuçlarını yeniden hesaplar ve kaydeder. Çoktan seçmelide eşleşmiş optik kayıtlar puanlanır;
    /// açık uçluda yüklenen notlar korunur. Her iki biçimde devamsızlar ve düzeltilmiş puanlar güncellenir.
    /// </summary>
    public async Task<NotlandirmaOzetDto> NotAsync(Sinav sinav, CancellationToken ct)
    {
        if (sinav.Bicim == SinavBicimi.AcikBiten)
        {
            var tum = await db.SinavSonuclari.Include(r => r.Cevaplar).Where(r => r.SinavId == sinav.Id)
                .ToDictionaryAsync(r => r.OgrenciId, ct);
            var var = tum.Values.Where(r => r.Katilim == KatilimDurumu.Katildi).Select(r => r.OgrenciId).ToHashSet();
            await KesinlestirAsync(sinav, tum, var, kaldirmaEski: false, ct);
            await db.SaveChangesAsync(ct);
            return new NotlandirmaOzetDto(var.Count, 0, [], []);
        }

        var uyarilar = new List<string>();
        var sorular = await db.SinavSorulari.AsNoTracking()
            .Where(q => q.SinavId == sinav.Id)
            .ToDictionaryAsync(q => q.Numara, ct);
        var anahtarlar = await AnahtarlarYukleAsync(sinav, ct);
        var iptal = IptalSorular(anahtarlar.Values);
        if (anahtarlar.Count == 0)
            uyarilar.Add("Cevap anahtarı girilmemiş; puanlama yapılamadı.");

        var soruPuanlari = SoruPuanlari(sinav, sorular.Values, iptal);
        // Karma sınavda açık uçlu soruların puanları ekrandan/Excel'den gelir; optik puanlama onlara dokunmaz.
        var acikIdler = sorular.Values.Where(q => SinavKurallari.AcikSoruMi(sinav, q.Numara)).Select(q => q.Id).ToHashSet();
        decimal AcikToplam(SinavSonucu r) => r.Cevaplar.Where(a => acikIdler.Contains(a.SinavSoruId)).Sum(a => a.Puan);

        var kayitlar = await db.OptikKayitlar.AsNoTracking()
            .Where(r => r.SinavId == sinav.Id && EslesenDurumlar.Contains(r.EslestirmeDurumu) && r.OnerilenOgrenciId != null)
            .OrderBy(r => r.SatirNumarasi)
            .ToListAsync(ct);

        var sonuclar = await db.SinavSonuclari
            .Include(r => r.Cevaplar)
            .Where(r => r.SinavId == sinav.Id)
            .ToDictionaryAsync(r => r.OgrenciId, ct);

        var notlanan = new HashSet<Guid>();
        var atlanan = 0;
        foreach (var kayit in kayitlar)
        {
            var ogrenciId = kayit.OnerilenOgrenciId!.Value;
            if (!sonuclar.TryGetValue(ogrenciId, out var sonuc))
            {
                sonuc = new SinavSonucu { SinavId = sinav.Id, OgrenciId = ogrenciId };
                db.SinavSonuclari.Add(sonuc);
                sonuclar[ogrenciId] = sonuc;
            }
            notlanan.Add(ogrenciId);

            // Sınava girmiş ama puanlanamayan öğrenci: sonuç puansız kalır (devamsız sayılmaz).
            var kitapcik = kayit.Kitapcik ?? (sinav.KitapcikSayisi == 1 ? "A" : null);
            if (anahtarlar.Count == 0 || kitapcik is null || !anahtarlar.TryGetValue(kitapcik, out var anahtar))
            {
                if (anahtarlar.Count > 0)
                {
                    atlanan++;
                    uyarilar.Add(kitapcik is null
                        ? $"Satır {kayit.SatirNumarasi}: kitapçık okunamadı, puanlanmadı."
                        : $"Satır {kayit.SatirNumarasi}: {kitapcik} kitapçığının cevap anahtarı yok, puanlanmadı.");
                }
                sonuc.Katilim = KatilimDurumu.Katildi;
                sonuc.Kitapcik = kitapcik;
                sonuc.OptikKayitId = kayit.Id;
                sonuc.HamPuan = null;
                sonuc.FinalPuani = null;
                db.SinavCevaplari.RemoveRange(sonuc.Cevaplar.Where(a => !acikIdler.Contains(a.SinavSoruId)));
                continue;
            }

            var cevaplar = sonuc.Cevaplar.ToDictionary(a => a.SinavSoruId);
            decimal toplam = 0;
            for (var konum = 1; konum <= anahtar.KonumaGoreDogru.Length; konum++)
            {
                var numara = anahtar.KonumdakiSoru[konum - 1];
                if (!sorular.TryGetValue(numara, out var soru))
                    continue;

                var verilen = VerilenSecenek(kayit.HamCevaplar, konum);
                var dogru = anahtar.KonumaGoreDogru[konum - 1];
                var puan = iptal.Contains(numara) || (verilen is { Length: 1 } && dogru.Contains(verilen))
                    ? soruPuanlari[numara]
                    : 0m;
                toplam += puan;

                if (!cevaplar.TryGetValue(soru.Id, out var cevap))
                {
                    cevap = new SinavCevabi { SinavSonucId = sonuc.Id, SinavSoruId = soru.Id };
                    sonuc.Cevaplar.Add(cevap);
                    cevaplar[soru.Id] = cevap;
                }
                cevap.VerilenSecenek = verilen;
                cevap.Puan = puan;
            }

            sonuc.Katilim = KatilimDurumu.Katildi;
            sonuc.Kitapcik = kitapcik;
            sonuc.OptikKayitId = kayit.Id;
            sonuc.HamPuan = decimal.Round(toplam + AcikToplam(sonuc), 2);
        }

        // Karma: optikte olmayıp açık uçlu puanı girilmiş öğrenci de sınava girmiş sayılır.
        if (sinav.Bicim == SinavBicimi.Karma)
            foreach (var sonuc in sonuclar.Values.Where(r => !notlanan.Contains(r.OgrenciId) && r.Cevaplar.Any(a => acikIdler.Contains(a.SinavSoruId))))
            {
                sonuc.Katilim = KatilimDurumu.Katildi;
                sonuc.HamPuan = decimal.Round(AcikToplam(sonuc), 2);
                notlanan.Add(sonuc.OgrenciId);
            }

        await KesinlestirAsync(sinav, sonuclar, notlanan, kaldirmaEski: true, ct);

        // 3.5 Hangi anahtar sürümüyle puanlandığı sınava yazılır (kitapçık → sürüm).
        var surumler = await Common.Surumleme.EnSonAsync(db, Common.Surumleme.CevapAnahtari, sinav.Id, ct);
        var izlenen = await db.Sinavlar.IgnoreQueryFilters().FirstAsync(e => e.Id == sinav.Id, ct);
        izlenen.CevapAnahtarSurumleri = anahtarlar.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(
            anahtarlar.Keys.Where(surumler.ContainsKey).Order().ToDictionary(b => b, b => surumler[b]));
        sinav.CevapAnahtarSurumleri = izlenen.CevapAnahtarSurumleri;
        await db.SaveChangesAsync(ct);
        return new NotlandirmaOzetDto(anahtarlar.Count == 0 ? 0 : notlanan.Count - atlanan, atlanan, iptal.Order().ToList(), uyarilar);
    }

    /// <summary>Ek puan değiştiğinde yalnızca düzeltilmiş puanları yeniden hesaplar ve kaydeder.</summary>
    public async Task FinalPuanlariYenidenHesaplaAsync(Sinav sinav, CancellationToken ct)
    {
        var sonuclar = await db.SinavSonuclari.Where(r => r.SinavId == sinav.Id && r.Katilim == KatilimDurumu.Katildi)
            .ToListAsync(ct);
        await DuzeltmelerUygulaAsync(sinav, sonuclar, ct);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Sınava girmeyenlerin sonuçları: sınıf listesindeyse devamsız yapılır, değilse (çoktan seçmelide) silinir.
    /// Listede olup sonucu olmayan öğrenciye devamsız sonuç eklenir. Ardından düzeltilmiş puanlar hesaplanır.
    /// </summary>
    private async Task KesinlestirAsync(
        Sinav sinav, Dictionary<Guid, SinavSonucu> sonuclar, HashSet<Guid> katilan, bool kaldirmaEski, CancellationToken ct)
    {
        var liste = (await db.SinavOgrencileri.AsNoTracking().Where(s => s.SinavId == sinav.Id).Select(s => s.OgrenciId)
            .ToListAsync(ct)).ToHashSet();

        foreach (var sonuc in sonuclar.Values.Where(r => !katilan.Contains(r.OgrenciId)).ToList())
        {
            if (liste.Contains(sonuc.OgrenciId))
            {
                sonuc.Katilim = KatilimDurumu.Devamsiz;
                sonuc.Kitapcik = null;
                sonuc.OptikKayitId = null;
                sonuc.HamPuan = null;
                sonuc.FinalPuani = null;
                db.SinavCevaplari.RemoveRange(sonuc.Cevaplar);
            }
            else if (kaldirmaEski)
            {
                db.SinavSonuclari.Remove(sonuc);
                sonuclar.Remove(sonuc.OgrenciId);
            }
        }

        foreach (var ogrenciId in liste.Where(id => !sonuclar.ContainsKey(id)))
        {
            var devamsiz = new SinavSonucu { SinavId = sinav.Id, OgrenciId = ogrenciId, Katilim = KatilimDurumu.Devamsiz };
            db.SinavSonuclari.Add(devamsiz);
            sonuclar[ogrenciId] = devamsiz;
        }

        await DuzeltmelerUygulaAsync(sinav, sonuclar.Values.Where(r => katilan.Contains(r.OgrenciId)).ToList(), ct);
    }

    private async Task DuzeltmelerUygulaAsync(Sinav sinav, List<SinavSonucu> var, CancellationToken ct)
    {
        var duzeltmeler = await db.PuanDuzeltmeleri.AsNoTracking()
            .Where(a => a.SinavSonucu.SinavId == sinav.Id)
            .GroupBy(a => a.SinavSonucId)
            .Select(g => new { SonucId = g.Key, Toplam = g.Sum(a => a.Miktar) })
            .ToDictionaryAsync(x => x.SonucId, x => x.Toplam, ct);

        foreach (var sonuc in var)
            sonuc.FinalPuani = sonuc.HamPuan is { } ham
                ? Math.Clamp(ham + duzeltmeler.GetValueOrDefault(sonuc.Id), 0, sinav.EnFazlaPuan)
                : null;
    }

    /// <summary>Asıl soru numarasına göre bir sorunun doğru cevap puanı (iptal edilenler dahil).</summary>
    public static Dictionary<int, decimal> SoruPuanlari(Sinav sinav, IEnumerable<SinavSorusu> sorular, HashSet<int> iptal)
    {
        var listeleme = sorular.ToList();
        // Karma sınavda soru puanları sabittir (açık uçlu soruların tavanı değişmesin): iptal edilen çoktan seçmeli
        // sorunun puanı yeniden dağıtılmaz, herkese tam verilir; sınavın toplamı korunur.
        if (!sinav.PuanlariDinamikDagit || sinav.Bicim == SinavBicimi.Karma)
            return listeleme.ToDictionary(q => q.Numara, q => q.EnYuksekPuan);

        // Dinamik dağıtım: iptal edilen sorunun puanı kalan sorulara eşit bölünür.
        var gecerli = listeleme.Count(q => !iptal.Contains(q.Numara));
        return listeleme.ToDictionary(q => q.Numara, q =>
            gecerli == 0 ? sinav.EnFazlaPuan / listeleme.Count
            : iptal.Contains(q.Numara) ? 0m
            : sinav.EnFazlaPuan / gecerli);
    }

    /// <summary>Optik cevap dizisinden (bkz. OpticalLineParser) verilen cevap: harf, "*" (çoklu), "?" (tanınmayan) ya da null (boş).</summary>
    private static string? VerilenSecenek(string hamCevaplar, int konum)
    {
        if (konum > hamCevaplar.Length)
            return null;
        return hamCevaplar[konum - 1] switch
        {
            OpticalTemplates.OptikDizeAyristiricisi.BosSimge => null,
            OpticalTemplates.OptikDizeAyristiricisi.CokluSimge => CokluIsaretleme,
            OpticalTemplates.OptikDizeAyristiricisi.GecersizSimge => GecersizIsaretleme,
            var c => c.ToString()
        };
    }
}
