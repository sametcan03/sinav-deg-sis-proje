using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Improvements;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <summary>
/// 6.2 Rapor üst bilgisi (yönerge: "Rapor üst bilgisinde yıl, dönem, bölüm, ders, öğretim elemanı, sınav türü ve rapor
/// tarihi bulunur"). Bütün indirilen raporlarda (PDF, Excel, Word) aynı alanlar aynı sırayla yazılır.
/// </summary>
public record RaporUstBilgiDto(
    string AkademikYil, string Donem, string Bolum, string Ders, string OgretimElemanlari, string SinavTuru, DateTime RaporTarihi,
    string? Fakulte = null)
{
    public const string TarihBicimi = "dd.MM.yyyy HH:mm";

    public IReadOnlyList<(string Etiket, string Deger)> Alanlar =>
    [
        ("Akademik yıl", AkademikYil), ("Dönem", Donem), ("Bölüm", Bolum), ("Ders", Ders),
        ("Öğretim elemanı", OgretimElemanlari), ("Sınav türü", SinavTuru),
        ("Rapor tarihi", RaporTarihi.ToString(TarihBicimi, RaporBicimi.Tr))
    ];
}

/// <summary>Biçimden bağımsız rapor: başlık, üst bilgi ve bölümler (paragraf ve tablo). PDF, Excel ve Word aynı belgeden üretilir.</summary>
public record RaporBelgesi(string Baslik, string DosyaKoku, RaporUstBilgiDto UstBilgi, List<RaporKismi> Bolumler);

public record RaporKismi(string AltBaslik, List<string> Paragraflar, RaporTablosu? Tablo = null);

public record RaporTablosu(string[] Basliklar, List<string[]> Satirlar);

/// <summary>Raporlarda ekranla aynı sayı biçimi: "58,8", "%58,8", boşsa "—".</summary>
public static class RaporBicimi
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string N(decimal value) => value.ToString("0.##", Tr);
    public static string N(decimal? value) => value is { } v ? N(v) : "—";
    public static string Yuzde(decimal? value) => value is { } v ? $"%{N(v)}" : "—";

    public static string Sezon(string donem) => donem switch
    {
        nameof(Core.Enums.Donem.Guz) => "Güz",
        nameof(Core.Enums.Donem.Bahar) => "Bahar",
        nameof(Core.Enums.Donem.Yaz) => "Yaz",
        _ => donem
    };

    public static string SinavTuru(string tur) => Enum.TryParse<SinavTuru>(tur, out var t) ? DegerlendirmePlani.Ad(t) : tur;

    /// <summary>Rapor tarihi Türkiye saatiyle.</summary>
    public static DateTime Simdi()
    {
        try
        {
            return TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Europe/Istanbul");
        }
        catch (TimeZoneNotFoundException)
        {
            return DateTime.UtcNow.AddHours(3);
        }
    }
}

/// <summary>Belgeyi biçime dönüştürür; değerler belgedeki metinlerle (dolayısıyla ekranla) aynıdır.</summary>
public interface IRaporBelgeCizicisi
{
    byte[] Pdf(RaporBelgesi belge);
    byte[] Excel(RaporBelgesi belge);
    byte[] Kelime(RaporBelgesi belge);
}

/// <summary>
/// 6.2 Rapor üst bilgisini veritabanından kurar. Erişim denetimi raporu üreten serviste yapılır; burası yalnız raporun
/// zaten görülebildiği sınav ya da ders için çağrılır.
/// </summary>
public class RaporUstBilgiServisi(IUygulamaDbBaglami db)
{
    public async Task<RaporUstBilgiDto> SinavAsync(Guid sinavId, CancellationToken ct)
    {
        var sinav = await db.Sinavlar.AsNoTracking().Where(e => e.Id == sinavId).Select(e => new { e.DersId, e.Tur, e.Ad })
            .FirstOrDefaultAsync(ct) ?? throw new BulunamadiHatasi("Sınav bulunamadı.");
        return await DersAsync(sinav.DersId, $"{DegerlendirmePlani.Ad(sinav.Tur)} ({sinav.Ad})", ct);
    }

    /// <param name="examType">Dönem raporlarında dersin bütün sınav türleri yazılır.</param>
    public async Task<RaporUstBilgiDto> DersAsync(Guid dersId, string? sinavTuru, CancellationToken ct)
    {
        var c = await db.Dersler.AsNoTracking().Where(x => x.Id == dersId)
            .Select(x => new
            {
                x.Kod, x.Ad, x.AkademikDonem.Yil, x.AkademikDonem.Sezon, Bolum = x.Bolum.Ad, Fakulte = x.Bolum.Fakulte.Ad
            })
            .FirstOrDefaultAsync(ct) ?? throw new BulunamadiHatasi("Ders bulunamadı.");
        var ogretimElemanlari = await db.DersOgretimElemanlari.AsNoTracking().Where(i => i.DersId == dersId)
            .Join(db.Kullanicilar, i => i.KullaniciId, u => u.Id, (i, u) => new { i.Rol, u.TamAd })
            .OrderBy(i => i.Rol).ThenBy(i => i.TamAd).Select(i => i.TamAd).ToListAsync(ct);
        if (sinavTuru is null)
        {
            var turler = await db.Sinavlar.AsNoTracking().Where(e => e.DersId == dersId).Select(e => e.Tur).Distinct().ToListAsync(ct);
            sinavTuru = turler.Count == 0 ? "—" : string.Join(", ", turler.Order().Select(DegerlendirmePlani.Ad));
        }
        return new RaporUstBilgiDto(c.Yil, RaporBicimi.Sezon(c.Sezon.ToString()), c.Bolum, $"{c.Kod} - {c.Ad}",
            ogretimElemanlari.Count == 0 ? "—" : string.Join(", ", ogretimElemanlari), sinavTuru, RaporBicimi.Simdi(), c.Fakulte);
    }

    /// <summary>Bölüm/fakülte raporu: ders ve öğretim elemanı satırlarda; üst bilgide kapsam yazılır.</summary>
    public static RaporUstBilgiDto Organizasyon(OrganizasyonRaporDto r) => new(r.AkademikYil, r.Donem,
        r.Bolum ?? $"{r.Fakulte} (bütün bölümler)", $"Bütün dersler ({r.Dersler.Count})", "Derslerin öğretim elemanları (tabloda)",
        "Bütün sınavlar", RaporBicimi.Simdi(), r.Fakulte);
}

/// <summary>6.2 Ekrandaki raporlardan biçimden bağımsız belge kurar; her tablo ekrandaki tabloyla aynı sütun ve değerleri taşır.</summary>
public static class RaporBelgeleri
{
    private static string N(decimal? v) => RaporBicimi.N(v);
    private static string P(decimal? v) => RaporBicimi.Yuzde(v);

    /// <summary>Öğrenci performansı raporu (Sınav → Öğrenci analizi).</summary>
    public static RaporBelgesi OgrenciBasarimi(RaporUstBilgiDto ustBilgi, SinavBilgiDto sinav, OgrenciAnalizDto a)
    {
        var satirlar = a.Ogrenciler.Select(s => new[] { s.OgrenciNo, s.TamAd, N(s.Puan) }
            .Concat(a.CiktiKodlari.Select(c => P(s.Oranlar.GetValueOrDefault(c))))
            .Append(s.ZayifSayi == 0 ? "—" : s.ZayifSayi.ToString()).ToArray()).ToList();
        var bolumler = new List<RaporKismi>
        {
            new("Öğrenci bazında çıktı başarısı" + (a.Anonimlestirilmis ? " (kimlik gizli)" : ""),
                [$"Çıktı başarısı: öğrencinin çıktıya bağlı sorulardan aldığı puanın (çok çıktılı soruda payı kadar) alınabilecek puana oranı. Eşik %{N(a.Esik)}."],
                new RaporTablosu(["Öğrenci no", "Ad soyad", "Puan", .. a.CiktiKodlari, "Eşik altı"], satirlar))
        };
        bolumler.AddRange(a.Ornekler.Select(p => new RaporKismi($"{p.Etiket} — {N(p.Puan)} / {N(sinav.EnFazlaPuan)}", [],
            new RaporTablosu(["Soru", "Cevap", "Doğru", "Puan"],
                p.Cevaplar.Select(x => new[] { x.Numara.ToString(), x.Verilen ?? "—", x.Dogru ?? "—", $"{N(x.Puan)} / {N(x.EnFazlaSkorlar)}" }).ToList()))));
        bolumler.Add(new RaporKismi("Not", ["Örnek kâğıtlar en yüksek, ortanca ve en düşük puanlı öğrenciden alınır; kimlik her zaman gizlidir."]));
        return new RaporBelgesi($"{sinav.Ad} — Öğrenci Performansı Raporu", $"{sinav.DersKodu}-{sinav.Ad}-ogrenci-performansi", ustBilgi, bolumler);
    }

    /// <summary>Ders öğrenme çıktısı raporu (Dönem Analizi → Öğrenme Çıktıları).</summary>
    public static RaporBelgesi DersCiktilari(RaporUstBilgiDto ustBilgi, DonemRaporDto r)
    {
        var c = r.Ders;
        var satirlar = r.Ciktilar.Select(o => new[] { RaporBicimi.SinavTuru(o.SinavTuru), o.Kod, o.Aciklama, P(o.BasariOrani), o.Duzey }).ToList();
        return new RaporBelgesi($"{c.Kod} - {c.Ad} — Ders Öğrenme Çıktısı Raporu", $"{c.Kod}_Ogrenme_Ciktilari", ustBilgi,
        [
            new("Öğrenme Çıktıları", satirlar.Count == 0 ? ["Ölçülmüş öğrenme çıktısı yok."] : [],
                new RaporTablosu(["Sınav", "Kod", "Öğrenme Çıktısı", "Başarı", "Düzey"], satirlar))
        ]);
    }

    /// <summary>Dönem değerlendirme raporu: Word dönem raporuyla aynı içerik.</summary>
    public static RaporBelgesi Donem(RaporUstBilgiDto ustBilgi, DonemRaporDto r)
    {
        var c = r.Ders;
        var s = r.Ozet;
        var plan = c.Plan is { Count: > 0 } ogeler ? ogeler : [new PlanOgeDto("Vize", c.VizeAgirligi), new PlanOgeDto("Final", c.FinalAgirligi)];
        var planMetni = string.Join(" · ", plan.Select(p => $"{RaporBicimi.SinavTuru(p.Tur)}{(p.Sayi > 1 ? $" ({p.Sayi})" : "")} %{p.Agirlik}"));
        // Öğrenci tablosu ekrandaki gibi: plandaki bileşenler, bütünleme sınavı varsa bütünleme; girmediyse "G".
        var vizeVarMi = plan.Any(p => p.Tur == "Vize");
        var finalVarMi = plan.Any(p => p.Tur == "Final");
        var butunlemeVarMi = r.Sinavlar.Any(e => e.Tur == "Butunleme");
        var digerleri = plan.Where(p => p.Tur is not ("Vize" or "Final")).ToList();
        string G(decimal? v) => v is null ? "G" : N(v);
        string W(PlanOgeDto p) => $"{RaporBicimi.SinavTuru(p.Tur)}{(p.Sayi > 1 ? $" (ort. {p.Sayi})" : "")} %{p.Agirlik}";
        var ogrenciBasliklari = new List<string> { "Öğrenci No", "Ad Soyad" };
        if (vizeVarMi) ogrenciBasliklari.Add(W(plan.First(p => p.Tur == "Vize")));
        ogrenciBasliklari.AddRange(digerleri.Select(W));
        if (finalVarMi) ogrenciBasliklari.Add(W(plan.First(p => p.Tur == "Final")));
        if (butunlemeVarMi) ogrenciBasliklari.Add("Bütünleme");
        ogrenciBasliklari.AddRange(["Ağırlıklı", "Harf", "Durum"]);
        var ogrenciSatirlari = r.Ogrenciler.Select(x =>
        {
            var hucreler = new List<string> { x.OgrenciNo, x.TamAd };
            if (vizeVarMi) hucreler.Add(G(x.Vize));
            hucreler.AddRange(digerleri.Select(p => G(x.Bilesenler?.GetValueOrDefault(p.Tur))));
            if (finalVarMi) hucreler.Add(G(x.Final));
            if (butunlemeVarMi) hucreler.Add(N(x.Butunleme));
            hucreler.AddRange([N(x.Agirlikli), x.Harf, (x.Gecen ? "Başarılı" : "Başarısız") + (x.Not is { } not ? $" ({not})" : "")]);
            return hucreler.ToArray();
        }).ToList();
        var bolumler = new List<RaporKismi>
        {
            new("Genel durum", [$"Değerlendirme planı: {planMetni}", $"Not kuralları sürüm {r.KurallarSurumu}"],
                new RaporTablosu(["Öğrenci", "Ağırlıklı ort.", "Medyan", "Std. sapma", "Başarılı", "Başarı oranı"],
                    [[s.OgrenciSayisi.ToString(), N(s.AgirlikliOrtalama), N(s.AgirlikliMedyan), N(s.AgirlikliStdSapmaDev), s.GecenSayi.ToString(), P(s.BasariOrani)]])),
            new("Harf dağılımı", [], new RaporTablosu(r.HarfDagilimi.Select(l => l.Harf).ToArray(),
                [r.HarfDagilimi.Select(l => l.Sayi.ToString()).ToArray()])),
            new("Öğrenci notları", r.Ogrenciler.Count == 0 ? ["Henüz sonuç yok."] : [], new RaporTablosu(ogrenciBasliklari.ToArray(), ogrenciSatirlari))
        };
        if (r.Ciktilar.Count > 0)
            bolumler.Add(new RaporKismi("Öğrenme Çıktıları", [], new RaporTablosu(["Sınav", "Kod", "Öğrenme Çıktısı", "Başarı", "Düzey"],
                r.Ciktilar.Select(o => new[] { RaporBicimi.SinavTuru(o.SinavTuru), o.Kod, o.Aciklama, P(o.BasariOrani), o.Duzey }).ToList())));
        if (r.Uyarilar.Count > 0)
            bolumler.Add(new RaporKismi("Uyarılar", r.Uyarilar.Select(w => $"• {w}").ToList()));
        return new RaporBelgesi($"{c.Kod} - {c.Ad} — Dönem Analiz Raporu", $"{c.Kod}_Donem_Raporu", ustBilgi, bolumler);
    }

    /// <summary>İyileştirme raporu (Sınav raporu → İyileştirme önerileri ve kararlar).</summary>
    public static RaporBelgesi Iyilestirmeler(RaporUstBilgiDto ustBilgi, SinavBilgiDto sinav, IReadOnlyList<IyilestirmeDto> listeleme)
    {
        var satirlar = listeleme.Select(a => new[]
        {
            a.Metin,
            a.Kaynak == "OgretimElemani" ? "Öğretim elemanı" : $"Yapay zekâ{(a.AiModeli is { } m ? $" ({m})" : "")}",
            string.Join(" · ", new[]
            {
                a.CiktiKodu, a.SoruNumaralari.Count > 0 ? $"sorular {string.Join(", ", a.SoruNumaralari)}" : null, a.OranDayanagi,
                a.BelirtilenOran is { } cr ? $"belirtilen {P(cr)}" : null, a.TabanOrani is { } br ? $"ölçülen {P(br)}" : null,
                a.Dayanak is { Length: > 0 } neden ? neden : null
            }.Where(x => !string.IsNullOrEmpty(x))),
            a.Kaynak == "OgretimElemani" ? "—" : a.Tutarli ? "Sayılarla tutarlı" : $"Sayılarla tutarsız: {a.DogrulamaNotu}",
            a.Durum switch
            {
                "Accepted" => "Kabul edildi", "Edited" => "Düzenlenerek kabul", "Reddedilen" => "Reddedildi", "Own" => "Öğretim elemanı değerlendirmesi",
                _ => "Karar bekliyor"
            } + (a.AsilMetin is { } o ? $" (yapay zekânın önerisi: {o})" : ""),
            a.KararVeren is null ? "—" : $"{a.KararVeren} · {a.KararZamani?.ToLocalTime().ToString(RaporUstBilgiDto.TarihBicimi, RaporBicimi.Tr)}"
                + (a.KararNotu is { } dn ? $" · {dn}" : "")
        }).ToList();
        return new RaporBelgesi($"{sinav.Ad} — İyileştirme Raporu", $"{sinav.DersKodu}-{sinav.Ad}-iyilestirme", ustBilgi,
        [
            new("İyileştirme önerileri ve kararlar", satirlar.Count == 0 ? ["Henüz öneri ya da değerlendirme yok."] :
                    [$"{listeleme.Count(a => a.Durum is "Accepted" or "Edited" or "Own")} önlem (kabul edilen, düzenlenen ya da öğretim elemanının kendi değerlendirmesi), " +
                     $"{listeleme.Count(a => a.Durum == "Proposed")} karar bekleyen öneri."],
                new RaporTablosu(["Öneri", "Kaynak", "Dayanak", "Doğrulama", "Karar", "Karar veren"], satirlar))
        ]);
    }

    /// <summary>Bölüm ya da fakülte raporu (Yönetim → Bölüm/Fakülte raporu).</summary>
    public static RaporBelgesi Organizasyon(RaporUstBilgiDto ustBilgi, OrganizasyonRaporDto r)
    {
        var fakulte = r.Kapsam == "Faculty";
        var biten = r.Dersler.Count(c => c.Tamamlanan);
        var bolumler = new List<RaporKismi>
        {
            new("Özet", [], new RaporTablosu(["Ders", "Değerlendirmesi tamamlanan", "Öğrenci (ders kaydı)", "Yetersiz çıktısı olan ders"],
                [[r.Dersler.Count.ToString(), $"{biten} / {r.Dersler.Count}", r.Dersler.Sum(c => c.OgrenciSayisi).ToString(),
                  r.Dersler.Count(c => c.ZayifCiktilar > 0).ToString()]]))
        };
        if (fakulte)
            bolumler.Add(new RaporKismi("Bölümler", [], new RaporTablosu(["Bölüm", "Ders", "Tamamlanan", "Öğrenci", "Ort. başarı", "Yetersiz çıktılı ders"],
                r.Bolumler.Select(d => new[] { d.Ad, d.DersSayisi.ToString(), d.TamamlananSayi.ToString(), d.OgrenciSayisi.ToString(),
                    P(d.OrtalamaBasariOrani), d.ZayifCiktiliDersler.ToString() }).ToList())));
        string[] basliklar = fakulte
            ? ["Ders", "Bölüm", "Öğretim elemanı", "Sınav", "Öğrenci", "Başarı", "Yetersiz ÖÇ", "Önlem", "Durum"]
            : ["Ders", "Öğretim elemanı", "Sınav", "Öğrenci", "Başarı", "Yetersiz ÖÇ", "Önlem", "Durum"];
        bolumler.Add(new RaporKismi("Derslerin değerlendirme durumu",
            r.Dersler.Count == 0 ? ["Bu dönemde ders yok."] :
                ["Tamamlanma: sınavı var, taslakta sınav yok, plandaki her bileşenin sınavı ve sonucu var, çıktı başarısı ölçülmüş ve en az bir değerlendirme/önlem yazılmış."],
            new RaporTablosu(basliklar, r.Dersler.Select(c => (fakulte
                    ? new[] { $"{c.Kod} {c.Ad}", c.Bolum, c.OgretimElemanlari }
                    : new[] { $"{c.Kod} {c.Ad}", c.OgretimElemanlari })
                .Concat([
                    $"{c.SinavSayisi}{(c.TaslakSayisi > 0 ? $" ({c.TaslakSayisi} taslak)" : "")}", c.OgrenciSayisi.ToString(),
                    P(c.OgrenciSayisi > 0 ? c.BasariOrani : null), c.ZayifCiktilar.ToString(), c.Olcerme.ToString(),
                    c.Tamamlanan ? "Tamamlandı" : $"Eksik: {string.Join(" · ", c.Eksik)}"
                ]).ToArray()).ToList())));
        var kok = (fakulte ? "Fakulte_Raporu_" : "Bolum_Raporu_") + r.DonemEtiketi.Replace(' ', '_');
        return new RaporBelgesi(r.Baslik, kok, ustBilgi, bolumler);
    }
}

/// <summary>İndirilen dosya: biçim adı (pdf, excel, word) → içerik, içerik türü ve dosya adı.</summary>
public static class RaporDosyasi
{
    public static (byte[] Baytlar, string IcerikTuru, string DosyaAdi) Ciz(IRaporBelgeCizicisi cizici, RaporBelgesi belge, string? bicim)
    {
        var kok = string.Join("_", belge.DosyaKoku.Split(Path.GetInvalidFileNameChars()));
        return (bicim ?? "").ToLowerInvariant() switch
        {
            "pdf" => (cizici.Pdf(belge), "application/pdf", kok + ".pdf"),
            "excel" or "xlsx" => (cizici.Excel(belge), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", kok + ".xlsx"),
            "word" or "docx" => (cizici.Kelime(belge), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", kok + ".docx"),
            _ => throw new HataliIstekHatasi("Biçim pdf, excel ya da word olmalı.", "format")
        };
    }
}
