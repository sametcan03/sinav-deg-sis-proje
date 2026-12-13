using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Outcomes;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <param name="DonemSecenekleri">Seçilebilir dönemler (fakültenin veritabanındaki dönemleri, yeniden eskiye).</param>
/// <param name="SeciliDonemId">Seçilen önceki dönem; boşsa bütün dönemler.</param>
public record DonemKarsilastirmaDto(string DersKodu, string DersAdi, List<DonemSutunDto> Donemler, List<CiktiKarsilastirmaSatirDto> Ciktilar,
    List<string> Notlar, List<OlcmeDto>? Olcerme = null, List<DonemSecenekDto>? DonemSecenekleri = null, Guid? SeciliDonemId = null);

/// <param name="DersId">Dersin o dönemdeki kaydı; o dönemde ders yoksa boş.</param>
/// <param name="AcikMi">Kullanıcı o dönemin ders raporunu açabilir (derse erişimi var).</param>
public record DonemSecenekDto(Guid DonemId, string Etiket, Guid? DersId, bool GuncelMi, bool AcikMi = false);

/// <summary>
/// 7.3 MÜDEK önlemi: kabul edilen/düzenlenen öneri ya da öğretim elemanının kendi önlemi. Effect, önlemin alındığı
/// dönemdeki çıktı başarısı (Baseline) ile sonraki dönemdeki başarı (NextRate) arasındaki fark (puan).
/// </summary>
public record OlcmeDto(Guid Id, string DonemEtiketi, string SinavAdi, string Metin, string? CiktiKodu, decimal? Taban,
    string Durum, string? KararVeren, DateTime? KararZamani, string? SonrakiDonemEtiketi, decimal? SonrakiOran, decimal? Etki, string EtkiNotu,
    List<EtkiOlcmeDto>? Etkiler = null);

/// <summary>7.3 "sonraki dönemlerdeki etkileri": önlemin alındığı dönemden sonraki her dönemde çıktı başarısı ve önlem
/// dönemine göre fark (puan). Çıktı o dönemde ölçülmediyse Rate/Effect boştur.</summary>
public record EtkiOlcmeDto(string DonemEtiketi, decimal? Oran, decimal? Etki);

/// <param name="Etiket">"2025-2026 Güz" gibi.</param>
/// <param name="Plan">5.4 O dönemin değerlendirme planı ("Vize %40 · Final %60"); dönem sonu başarısı bu planla hesaplandı.</param>
public record DonemSutunDto(Guid DersId, string Etiket, bool GuncelMi, int OgrenciSayisi, decimal AgirlikliOrtalama, decimal BasariOrani,
    string? Plan = null);

public record CiktiKarsilastirmaSatirDto(string Kod, string? GuncelAciklama, List<CiktiDonemHucreDto> Hucreler);

/// <param name="Degisiklik">null: aynı tanım; Changed: tanım farklı; New: o dönemde yoktu; Removed: bu dönemde yok.</param>
public record CiktiDonemHucreDto(decimal? BasariOrani, string? Aciklama, string? Degisiklik);

/// <summary>
/// 5.4 Önceki dönemlerle karşılaştırma: aynı bölümün aynı kodlu dersinin bütün dönemlerinde dönem sonu başarı ve
/// çıktı başarısı. O dönemdeki çıktı tanımı bugünkünden farklıysa belirtilir (karşılaştırma tanım değiştiği için
/// doğrudan yapılamayabilir). Yalnız özet değerler gösterilir; öğrenci bilgisi yoktur.
/// </summary>
public class DonemKarsilastirmaServisi(IUygulamaDbBaglami db, DersKapsami kapsam, DonemRaporServisi donemler)
{
    /// <param name="donemId">Seçilen dönem: yalnız bu dönem ile dersin bu dönemi karşılaştırılır (boşsa hepsi).</param>
    public async Task<DonemKarsilastirmaDto> KarsilastirAsync(Guid dersId, CancellationToken ct, Guid? donemId = null)
    {
        var gorunur = await kapsam.GorunurDerslerAsync(ct);
        var guncel = await gorunur.Where(c => c.Id == dersId)
                .Select(c => new { c.Id, c.Kod, c.Ad, c.BolumId, c.AkademikDonemId, c.Bolum.FakulteId })
                .FirstOrDefaultAsync(ct)
            ?? throw new BulunamadiHatasi("Ders bulunamadı.");

        var esler = (await db.Dersler.AsNoTracking()
                .Where(c => c.Kod == guncel.Kod && c.BolumId == guncel.BolumId)
                .Select(c => new { c.Id, c.AkademikDonemId, c.AkademikDonem.Yil, c.AkademikDonem.Sezon })
                .ToListAsync(ct))
            .OrderBy(c => c.Yil).ThenBy(c => c.Sezon).ToList();
        var idler = esler.Select(p => p.Id).ToList();
        var tanimlar = (await db.OgrenmeCiktilari.AsNoTracking()
                .Where(o => idler.Contains(o.DersId) && o.DegistirenId == null)
                .Select(o => new { o.DersId, o.Numara, o.Aciklama })
                .ToListAsync(ct))
            .ToLookup(o => o.DersId);

        var sutunlar = new List<DonemSutunDto>();
        var oranlar = new Dictionary<Guid, Dictionary<string, decimal?>>();
        foreach (var es in esler)
        {
            var rapor = await donemler.HedefIcinKurAsync(db.Dersler.AsNoTracking(), es.Id, ct);
            var plan = rapor.Ders.Plan is { Count: > 0 } ogeler
                ? string.Join(" · ", ogeler.Select(p => $"{(Enum.TryParse<SinavTuru>(p.Tur, out var t) ? Grading.DegerlendirmePlani.Ad(t) : p.Tur)}{(p.Sayi > 1 ? $" ({p.Sayi})" : "")} %{p.Agirlik}"))
                : null;
            sutunlar.Add(new DonemSutunDto(es.Id, $"{es.Yil} {Sezon(es.Sezon)}", es.Id == guncel.Id,
                rapor.Ozet.OgrenciSayisi, rapor.Ozet.AgirlikliOrtalama, rapor.Ozet.BasariOrani, plan));
            oranlar[es.Id] = rapor.Ciktilar.GroupBy(o => o.Kod)
                .ToDictionary(g => g.Key, g => g.Any(o => o.BasariOrani is not null)
                    ? (decimal?)decimal.Round(g.Where(o => o.BasariOrani is not null).Average(o => o.BasariOrani!.Value), 1)
                    : null);
        }

        var guncelTanimlar = tanimlar[guncel.Id].ToDictionary(o => o.Numara, o => o.Aciklama);
        var numaralar = tanimlar.SelectMany(g => g.Select(o => o.Numara)).Distinct().Order().ToList();
        var notlar = new List<string>();
        var satirlar = numaralar.Select(n =>
        {
            var kod = CiktiServisi.Kod(n);
            var simdiMetin = guncelTanimlar.GetValueOrDefault(n);
            var hucreler = esler.Select(p =>
            {
                var then = tanimlar[p.Id].FirstOrDefault(o => o.Numara == n)?.Aciklama;
                var degisiklik = p.Id == guncel.Id ? (simdiMetin is null ? "Removed" : null)
                    : then is null ? "New"
                    : simdiMetin is null ? "Removed"
                    : Normallestir(then) != Normallestir(simdiMetin) ? "Changed" : null;
                return new CiktiDonemHucreDto(oranlar[p.Id].GetValueOrDefault(kod), then, degisiklik);
            }).ToList();
            foreach (var (hucre, i) in hucreler.Select((c, i) => (c, i)).Where(x => x.c.Degisiklik == "Changed"))
                notlar.Add($"{kod}: {sutunlar[i].Etiket} döneminde tanım farklıydı (\"{hucre.Aciklama}\"); başarı oranları doğrudan karşılaştırılamaz.");
            return new CiktiKarsilastirmaSatirDto(kod, simdiMetin, hucreler);
        }).ToList();
        if (esler.Count == 1)
            notlar.Add("Bu dersin önceki dönem kaydı yok.");
        // 5.4 Dönem sonu sonuçları her dönemin kendi planıyla hesaplanır; plan farklıysa belirtilir.
        var guncelPlan = sutunlar.First(c => c.GuncelMi).Plan;
        foreach (var c in sutunlar.Where(c => !c.GuncelMi && c.Plan != guncelPlan))
            notlar.Add($"{c.Etiket} döneminin değerlendirme planı farklıydı ({c.Plan ?? "—"}; bu dönem {guncelPlan ?? "—"}); dönem sonu başarıları kendi planlarıyla hesaplandı.");

        // 7.3 Önlemler ve sonraki dönemdeki etkileri.
        var islemler = await db.IyilestirmeIslemleri.AsNoTracking()
            .Where(a => idler.Contains(a.DersId) && (a.Durum == "Accepted" || a.Durum == "Edited" || a.Durum == "Own"))
            .Select(a => new { a.Id, a.DersId, a.Metin, a.CiktiNumarasi, a.TabanOrani, a.Durum, a.KararVerenKullaniciId, a.KararZamani, Sinav = a.Sinav.Ad })
            .ToListAsync(ct);
        var kararVerenler = await db.Kullanicilar.AsNoTracking().Where(u => islemler.Select(a => a.KararVerenKullaniciId).Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.TamAd, ct);
        var olcerme = islemler.Select(a =>
        {
            var dizin = esler.FindIndex(p => p.Id == a.DersId);
            var sonraki = dizin + 1 < esler.Count ? esler[dizin + 1] : null;
            var kod = a.CiktiNumarasi is { } n ? CiktiServisi.Kod(n) : null;
            decimal? sonrakiOran = sonraki is not null && kod is not null ? oranlar[sonraki.Id].GetValueOrDefault(kod) : null;
            decimal? etki = sonrakiOran is { } nr && a.TabanOrani is { } b ? decimal.Round(nr - b, 1) : null;
            var degisenTanim = sonraki is not null && a.CiktiNumarasi is { } on
                && tanimlar[sonraki.Id].FirstOrDefault(o => o.Numara == on)?.Aciklama is { } nd
                && tanimlar[a.DersId].FirstOrDefault(o => o.Numara == on)?.Aciklama is { } od
                && Normallestir(nd) != Normallestir(od);
            var not = kod is null ? "Önlem bir çıktıya bağlı değil; etki ölçülmez."
                : sonraki is null ? "Sonraki dönem verisi henüz yok."
                : sonrakiOran is null ? "Sonraki dönemde bu çıktı ölçülmedi."
                : etki is null ? "Önlemin alındığı dönemde ölçüm yok."
                : (etki > 0 ? $"{etki:0.#} puan arttı" : etki < 0 ? $"{-etki:0.#} puan azaldı" : "Değişmedi")
                  + (degisenTanim ? " (çıktı tanımı değişti; dikkatle yorumlanmalı)" : "");
            var etkiler = kod is null ? [] : esler.Skip(dizin + 1).Select((p, i) =>
            {
                decimal? r = oranlar[p.Id].TryGetValue(kod, out var v) ? v : null;
                return new EtkiOlcmeDto(sutunlar[dizin + 1 + i].Etiket, r,
                    r is { } rv && a.TabanOrani is { } bv ? decimal.Round(rv - bv, 1) : null);
            }).ToList();
            return new OlcmeDto(a.Id, sutunlar[dizin].Etiket, a.Sinav, a.Metin, kod, a.TabanOrani, a.Durum,
                a.KararVerenKullaniciId is { } d ? kararVerenler.GetValueOrDefault(d) : null, a.KararZamani,
                sonraki is null ? null : sutunlar[dizin + 1].Etiket, sonrakiOran, etki, not, etkiler);
        }).OrderBy(m => m.DonemEtiketi).ThenBy(m => m.CiktiKodu).ToList();

        // Dönem seçici: fakültenin veritabanındaki bütün dönemleri; seçilen dönem bu dönemle yan yana gösterilir.
        var acilabilir = (await gorunur.Where(c => idler.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct)).ToHashSet();
        var secenekler = (await db.AkademikDonemler.AsNoTracking().Where(t => t.FakulteId == guncel.FakulteId)
                .Select(t => new { t.Id, t.Yil, t.Sezon }).ToListAsync(ct))
            .OrderByDescending(t => t.Yil).ThenByDescending(t => t.Sezon)
            .Select(t => new DonemSecenekDto(t.Id, $"{t.Yil} {Sezon(t.Sezon)}", esler.FirstOrDefault(p => p.AkademikDonemId == t.Id)?.Id,
                t.Id == guncel.AkademikDonemId))
            .Select(o => o with { AcikMi = o.DersId is { } cid && acilabilir.Contains(cid) })
            .ToList();
        if (donemId is { } secili && secili != guncel.AkademikDonemId)
        {
            var secenek = secenekler.FirstOrDefault(o => o.DonemId == secili) ?? throw new BulunamadiHatasi("Dönem bulunamadı.");
            var koruma = esler.Select((p, i) => (p, i)).Where(x => x.p.Id == guncel.Id || x.p.AkademikDonemId == secili).Select(x => x.i).ToList();
            var etiketler = koruma.Select(i => sutunlar[i].Etiket).ToHashSet();
            sutunlar = koruma.Select(i => sutunlar[i]).ToList();
            satirlar = satirlar.Select(r => r with { Hucreler = koruma.Select(i => r.Hucreler[i]).ToList() }).ToList();
            notlar = notlar.Where(n => n == "Bu dersin önceki dönem kaydı yok." || etiketler.Any(l => n.Contains(l))).ToList();
            if (secenek.DersId is null)
                notlar.Insert(0, $"{secenek.Etiket} döneminde bu ders ({guncel.Kod}) yok.");
            olcerme = olcerme.Where(m => etiketler.Contains(m.DonemEtiketi)).ToList();
        }

        return new DonemKarsilastirmaDto(guncel.Kod, guncel.Ad, sutunlar, satirlar, notlar, olcerme, secenekler,
            donemId is { } sid && sid != guncel.AkademikDonemId ? sid : null);
    }

    private static string Normallestir(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();

    private static string Sezon(Donem t) => t switch { Donem.Guz => "Güz", Donem.Bahar => "Bahar", Donem.Yaz => "Yaz", _ => t.ToString() };
}
