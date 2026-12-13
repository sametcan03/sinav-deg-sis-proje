using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Bologna;

/// <summary>
/// "Bologna'dan Dersleri Getir" (yönerge §2, gereksinim 2.2): Bölüm Başkanlığı, Bologna bilgi paketinden alınan ders ve
/// öğrenme çıktısı listesini (Excel/CSV) yükler. Sistem dosyayı bölümün seçilen dönemdeki dersleriyle karşılaştırır;
/// değişiklikler ancak onaylanınca uygulanır. Eski kayıtlar bozulmaz: soruya bağlanmış öğrenme çıktısı değişirse yeni
/// sürümü açılır, eski sınavlar eski sürümde kalır (2.3); Bologna'da artık olmayan çıktı silinmez (yalnızca bildirilir).
/// Dosya biçimi (tek sayfa, her satır bir çıktı): Ders Kodu | Ders Adı | Yarıyıl | Kredi | AKTS | ÖÇ No | Öğrenme Çıktısı.
/// Ders bilgileri dersin ilk satırından okunur.
/// </summary>
public class BolognaIceAktarmaServisi(IUygulamaDbBaglami db, KurumKapsami kurum, ITabloOkuyucusu okuyucu, NotKurallariServisi kurallar)
{
    public Task<BolognaOnizlemeDto> OnizlemeAsync(Guid bolumId, Guid donemId, string dosyaAdi, byte[] veri, CancellationToken ct)
    {
        var (dersler, uyarilar) = Ayristir(dosyaAdi, veri);
        return OnizlemeAsync(bolumId, donemId, dersler, uyarilar, ct);
    }

    public Task<BolognaUygulamaSonucDto> UygulaAsync(Guid bolumId, Guid donemId, string dosyaAdi, byte[] veri, CancellationToken ct)
    {
        var (dersler, uyarilar) = Ayristir(dosyaAdi, veri);
        return UygulaAsync(bolumId, donemId, dersler, uyarilar, ct);
    }

    /// <summary>
    /// Okunmuş <see cref="BolognaCourse"/> listesiyle karşılaştırma; dosya yüklemesi de bunu kullanır.
    /// </summary>
    public async Task<BolognaOnizlemeDto> OnizlemeAsync(Guid bolumId, Guid donemId, List<BolognaDersi> dersler, List<string> uyarilar,
        CancellationToken ct)
    {
        await IzinliDogrulaAsync(bolumId, donemId, ct);
        return await KarsilastirAsync(bolumId, donemId, dersler, uyarilar, ct);
    }

    /// <summary>Karşılaştırmayı yeniden yapar ve değişiklikleri uygular.</summary>
    public async Task<BolognaUygulamaSonucDto> UygulaAsync(Guid bolumId, Guid donemId, List<BolognaDersi> ayristirilan, List<string> uyarilar,
        CancellationToken ct)
    {
        await IzinliDogrulaAsync(bolumId, donemId, ct);
        var onizleme = await KarsilastirAsync(bolumId, donemId, ayristirilan, uyarilar, ct);
        var varsayilanPlan = await Courses.DersServisi.VarsayilanPlanAsync(db, donemId, ct);

        int olusturulan = 0, guncellenen = 0, eklenen = 0, degisenCiktilar = 0, korunan = 0;
        foreach (var degisiklik in onizleme.Dersler.Where(c => c.Durum != "Same"))
        {
            var kaynak = ayristirilan.First(p => p.Kod == degisiklik.Kod);
            Ders ders;
            if (degisiklik.DersId is { } id)
            {
                ders = await db.Dersler.FirstAsync(c => c.Id == id, ct);
                guncellenen++;
            }
            else
            {
                ders = new Ders
                {
                    Kod = kaynak.Kod, BolumId = bolumId, AkademikDonemId = donemId,
                    VizeAgirligi = DegerlendirmePlani.VizeAgirligi(varsayilanPlan), DegerlendirmePlani = DegerlendirmePlani.Serilestir(varsayilanPlan)
                };
                db.Dersler.Add(ders);
                olusturulan++;
            }
            ders.Ad = kaynak.Ad;
            ders.Yariyil = kaynak.Yariyil;
            ders.Kredi = kaynak.Kredi;
            ders.Akts = kaynak.Akts;

            var mevcut = degisiklik.DersId is { } cid
                ? await db.OgrenmeCiktilari.Where(o => o.DersId == cid && o.DegistirenId == null).ToDictionaryAsync(o => o.Numara, ct)
                : [];
            foreach (var o in degisiklik.Ciktilar)
            {
                switch (o.Cesit)
                {
                    case "Added":
                        db.OgrenmeCiktilari.Add(new OgrenmeCiktisi
                            { DersId = ders.Id, Numara = o.Numara, Aciklama = o.YeniAciklama!, Kaynak = CiktiKaynagi.Bologna });
                        eklenen++;
                        break;
                    case "Changed":
                        mevcut[o.Numara].Aciklama = o.YeniAciklama!;
                        mevcut[o.Numara].Kaynak = CiktiKaynagi.Bologna;
                        degisenCiktilar++;
                        break;
                    case "Versioned":
                        // Soruya bağlı: eski sürüm eski sınavlarda kalır, yeni sürüm açılır (gereksinim 2.3).
                        Outcomes.CiktiServisi.GozdenGecir(db, mevcut[o.Numara], o.YeniAciklama!, CiktiKaynagi.Bologna);
                        korunan++;
                        break;
                }
            }
        }
        await db.SaveChangesAsync(ct);
        return new BolognaUygulamaSonucDto(olusturulan, guncellenen, eklenen, degisenCiktilar, korunan, onizleme.Uyarilar);
    }

    // ---------- Karşılaştırma ----------

    private async Task<BolognaOnizlemeDto> KarsilastirAsync(
        Guid bolumId, Guid donemId, List<BolognaDersi> ayristirilan, List<string> uyarilar, CancellationToken ct)
    {
        var kodlar = ayristirilan.Select(p => p.Kod).ToList();
        var guncel = await db.Dersler.AsNoTracking()
            .Where(c => c.BolumId == bolumId && c.AkademikDonemId == donemId && kodlar.Contains(c.Kod))
            .ToDictionaryAsync(c => c.Kod, ct);
        var idler = guncel.Values.Select(c => c.Id).ToList();
        var ciktilar = (await db.OgrenmeCiktilari.AsNoTracking()
                .Where(o => idler.Contains(o.DersId) && o.DegistirenId == null)
                .Select(o => new
                {
                    o.DersId, o.Numara, o.Aciklama,
                    Bagli = db.SoruCiktilari.Count(q => q.OgrenmeCiktiId == o.Id)
                })
                .ToListAsync(ct))
            .ToLookup(o => o.DersId);

        // Başka bölümde aynı kodla ders varsa çakışma uyarısı.
        var baskaca = await db.Dersler.AsNoTracking()
            .Where(c => c.AkademikDonemId == donemId && c.BolumId != bolumId && kodlar.Contains(c.Kod))
            .Select(c => c.Kod).ToListAsync(ct);
        foreach (var kod in baskaca)
            uyarilar.Add($"{kod}: bu dönemde başka bölümde aynı kodla ders var; atlandı.");

        var sonuc = new List<DersDegisiklikDto>();
        foreach (var p in ayristirilan.Where(p => !baskaca.Contains(p.Kod)))
        {
            if (!guncel.TryGetValue(p.Kod, out var c))
            {
                sonuc.Add(new DersDegisiklikDto(p.Kod, p.Ad, "New", null, [],
                    p.Ciktilar.Select(o => new CiktiDegisiklikDto(o.Numara, "Added", null, o.Aciklama, 0)).ToList()));
                continue;
            }

            var alanlar = new List<string>();
            void Alan(string etiket, string? eskiDeger, string? yeniDeger)
            {
                if ((eskiDeger ?? "") != (yeniDeger ?? ""))
                    alanlar.Add($"{etiket}: {(string.IsNullOrEmpty(eskiDeger) ? "—" : eskiDeger)} → {(string.IsNullOrEmpty(yeniDeger) ? "—" : yeniDeger)}");
            }
            Alan("Ad", c.Ad, p.Ad);
            Alan("Yarıyıl", c.Yariyil?.ToString(), p.Yariyil?.ToString());
            Alan("Kredi", N(c.Kredi), N(p.Kredi));
            Alan("AKTS", N(c.Akts), N(p.Akts));

            var benim = ciktilar[c.Id].ToDictionary(o => o.Numara);
            var degisiklikler = new List<CiktiDegisiklikDto>();
            foreach (var o in p.Ciktilar)
            {
                if (!benim.TryGetValue(o.Numara, out var eski))
                    degisiklikler.Add(new CiktiDegisiklikDto(o.Numara, "Added", null, o.Aciklama, 0));
                else if (eski.Aciklama.Trim() != o.Aciklama)
                    degisiklikler.Add(new CiktiDegisiklikDto(o.Numara, eski.Bagli > 0 ? "Versioned" : "Changed", eski.Aciklama, o.Aciklama, eski.Bagli));
            }
            foreach (var eski in benim.Values.Where(m => p.Ciktilar.All(o => o.Numara != m.Numara)))
                degisiklikler.Add(new CiktiDegisiklikDto(eski.Numara, "Removed", eski.Aciklama, null, eski.Bagli));

            var durum = alanlar.Count > 0 || degisiklikler.Any(x => x.Cesit is "Added" or "Changed" or "Versioned") ? "Changed" : "Same";
            sonuc.Add(new DersDegisiklikDto(p.Kod, p.Ad, durum, c.Id, alanlar, degisiklikler.OrderBy(x => x.Numara).ToList()));
        }
        return new BolognaOnizlemeDto(bolumId, donemId, sonuc.OrderBy(r => r.Kod).ToList(), uyarilar);
    }

    // ---------- Dosya ----------

    private (List<BolognaDersi> Dersler, List<string> Uyarilar) Ayristir(string dosyaAdi, byte[] veri)
    {
        var tablo = SayfaTablosu.Oku(okuyucu, dosyaAdi, veri, ["Ders Kodu", "Kod"], ["Ders Adı", "Ad"]);
        int? kod = tablo.Sutun("Ders Kodu", "Kod"), ad = tablo.Sutun("Ders Adı", "Ad"),
            yariyil = tablo.Sutun("Yarıyıl", "Yariyil", "Dönem"), kredi = tablo.Sutun("Kredi"),
            akts = tablo.Sutun("AKTS", "ECTS"), numara = tablo.Sutun("ÖÇ No", "OC No", "Çıktı No"),
            metin = tablo.Sutun("Öğrenme Çıktısı", "Öğrenme Çıktıları", "Çıktı");

        var uyarilar = new List<string>();
        var dersler = new Dictionary<string, (BolognaDersi Ders, List<BolognaCiktisi> Ciktilar)>();
        foreach (var (satir, hucreler) in tablo.VeriSatirlari())
        {
            var c = SayfaTablosu.Hucre(hucreler, kod).ToUpperInvariant().Replace(" ", "");
            if (c.Length == 0) { uyarilar.Add($"Satır {satir}: ders kodu boş, atlandı."); continue; }
            if (c.Length > 20) { uyarilar.Add($"Satır {satir}: ders kodu 20 karakterden uzun, atlandı."); continue; }

            if (!dersler.TryGetValue(c, out var girdi))
            {
                var n = SayfaTablosu.Hucre(hucreler, ad);
                if (n.Length == 0) { uyarilar.Add($"Satır {satir}: {c} dersinin adı boş, atlandı."); continue; }
                girdi = (new BolognaDersi(c, n, Int(SayfaTablosu.Hucre(hucreler, yariyil)), Ondalik(SayfaTablosu.Hucre(hucreler, kredi)),
                    Ondalik(SayfaTablosu.Hucre(hucreler, akts)), []), []);
                dersler[c] = girdi;
            }

            var t = SayfaTablosu.Hucre(hucreler, metin);
            if (t.Length == 0) continue;
            var no = Int(SayfaTablosu.Hucre(hucreler, numara)) ?? girdi.Ciktilar.Count + 1;
            if (girdi.Ciktilar.Any(o => o.Numara == no)) { uyarilar.Add($"Satır {satir}: {c} ÖÇ{no} iki kez var, ilki alındı."); continue; }
            girdi.Ciktilar.Add(new BolognaCiktisi(no, t.Length > 1000 ? t[..1000] : t));
        }
        if (dersler.Count == 0)
            throw new HataliIstekHatasi("Dosyada ders bulunamadı.");
        return (dersler.Values.Select(e => e.Ders with { Ciktilar = e.Ciktilar.OrderBy(o => o.Numara).ToList() }).ToList(), uyarilar);
    }

    private static int? Int(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;
    private static decimal? Ondalik(string s) =>
        decimal.TryParse(s.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;
    private static string? N(decimal? d) => d?.ToString("0.##", CultureInfo.InvariantCulture);

    // ---------- Yetki ----------

    /// <summary>Bölümün Bölüm Başkanlığı, fakültenin açık dönemi.</summary>
    private async Task IzinliDogrulaAsync(Guid bolumId, Guid donemId, CancellationToken ct)
    {
        await kurum.BaskaniOldugunuDogrulaAsync(bolumId, ct, "Bologna'dan ders aktarımını bölümün Bölüm Başkanlığı yapar.");
        var fakulteId = await kurum.BolumunFakultesiAsync(bolumId, ct);
        var donem = await db.AkademikDonemler.AsNoTracking().FirstOrDefaultAsync(t => t.Id == donemId, ct);
        if (donem is null || donem.FakulteId != fakulteId)
            throw new HataliIstekHatasi("Dönem bulunamadı ya da bölümün fakültesine ait değil.", "AcademicTermId");
        if (donem.Durum != DonemDurumu.Acik)
            throw new HataliIstekHatasi("Aktarım yalnızca açık döneme yapılır.", "AcademicTermId");
    }
}
