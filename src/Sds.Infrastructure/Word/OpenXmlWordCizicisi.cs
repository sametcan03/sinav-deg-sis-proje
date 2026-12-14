using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Sds.Application.Abstractions;
using Sds.Application.Improvements;
using Sds.Application.Reports;

namespace Sds.Infrastructure.Word;

/// <summary>
/// 7.1 Word raporları (OpenXML). Sınav analiz raporu: genel durum, güvenirlik, çıktılar (hesabıyla), soru analizi,
/// yapay zekâ yorumu ve iyileştirme önerilerinin kararları. Dönem raporu: plan, özet, öğrenci notları.
/// Öğrenci kimliği yalnız dönem raporunun not listesinde (öğretim elemanının resmi listesi) bulunur.
/// </summary>
public sealed class OpenXmlWordCizicisi : IWordRaporCizicisi
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private static string N(decimal? v) => v is { } x ? x.ToString("0.##", Tr) : "—";
    private static string P(decimal? v) => v is { } x ? $"%{N(x)}" : "—";

    public byte[] SinavRaporu(SinavRaporDto r, IReadOnlyList<IyilestirmeDto> iyilestirmeler, RaporUstBilgiDto? ustBilgi = null) => Kur(govde =>
    {
        var e = r.Sinav;
        AltBaslik(govde, $"{e.DersKodu} - {e.DersAdi}", 2);
        AltBaslik(govde, $"{e.Ad} — Sınav Analiz Raporu", 1);
        if (ustBilgi is not null)
            Reports.RaporBelgeCizicisi.KelimeUstBilgisi(govde, ustBilgi);
        Para(govde, $"{e.AkademikYil} · {e.BolumAdi} · Sınav tarihi {e.SinavTarihi.ToString("d MMMM yyyy", Tr)} · {e.SoruSayisi} soru · " +
                   $"{N(e.EnFazlaPuan)} puan · {e.OgrenciSayisi} öğrenci (girmeyen {e.DevamsizSayi})");

        AltBaslik(govde, "Genel durum", 2);
        Tablo(govde, ["Ortalama", "Medyan", "Std. sapma", "En düşük / en yüksek", $"Başarı (≥{N(r.Ozet.GecmeEsigi)})"],
            [[N(r.Ozet.Ortalama), N(r.Ozet.Medyan), N(r.Ozet.StdSapmaDev), $"{N(r.Ozet.EnAz)} / {N(r.Ozet.EnFazla)}", P(r.Ozet.BasariOrani)]]);
        if (r.Guvenirlik is { } rel)
            Para(govde, $"Güvenirlik ({rel.Yontem}): " + (rel.Katsayi is { } c ? $"{N(c)} — {rel.Yorum}" : rel.Yorum));

        AltBaslik(govde, "Öğrenme çıktılarına göre başarı", 2);
        Tablo(govde, ["Kod", "Kazanım", "Sorular", "Puan", "Başarı", "Öğrenci", "Eşik altı", "Düzey"],
            r.Ciktilar.Select(o => new[] { o.Kod, o.Aciklama, string.Join(", ", o.SoruNumaralari), N(o.Puan), P(o.BasariOrani),
                o.OgrenciSayisi == 0 ? "—" : o.OgrenciSayisi.ToString(), P(o.EsikOraniAltindaOgrenciler), o.Duzey }).ToList());
        foreach (var o in r.Ciktilar.Where(o => o.Katkilar is { Count: > 0 }))
            Para(govde, $"{o.Kod} hesabı: " + string.Join(" + ", o.Katkilar!.Select(c =>
                $"S{c.SoruNumarasi} ({N(c.AtfedilenPuan)} puan{(c.Pay < 100 ? $", pay %{N(c.Pay)}" : "")}, ort. {N(c.OrtalamaKazanilan)})")) +
                $" → {P(o.BasariOrani)}", kucuk: true);
        if (r.CiktiToplamlari is { EslenenPuan: > 0 } t)
            Para(govde, $"Çıktılara dağıtılan puan {N(t.AtfedilenPuan)} / eşleştirilen puan {N(t.EslenenPuan)} (her soru bir kez sayılır) • " +
                       $"Genel çıktı başarısı {P(t.GenelBasari)}");

        AltBaslik(govde, "Soru analizi", 2);
        Tablo(govde, ["No", "Konu", "Kazanım", "Doğru", "Yanlış", "Boş", "Güçlük", "Ayırt edicilik", "Dağılım"],
            r.Sorular.Select(q => new[]
            {
                q.Numara.ToString(), q.Iptal ? "İptal" : q.Konu ?? "—", string.Join(", ", q.CiktiKodlari), P(q.DogruOran), P(q.YanlisOran),
                P(q.BosOran), q.Gucluk is { } p ? $"{N(p)} {q.GuclukDuzeyi}" : q.GuclukDuzeyi ?? "—",
                q.AyirtEdicilik is { } d ? $"{N(d)} {q.AyirtEdicilikDuzeyi}" : q.AyirtEdicilikDuzeyi ?? "—",
                q.SecenekOranlari is { } op ? string.Join(" ", op.Where(x => x.Value > 0).Select(x => $"{x.Key} {P(x.Value)}"))
                : q.PuanKutulari is { } b ? string.Join(" ", b.Where(x => x.Sayi > 0).Select(x => $"{x.Etiket}:{x.Sayi}")) : ""
            }).ToList());

        if (r.GenelDegerlendirme is { } gd)
        {
            AltBaslik(govde, "Sınavın genel değerlendirmesi", 2);
            foreach (var paragraf in gd.Metin.Split('\n'))
                Para(govde, paragraf);
        }
        else if (r.AiAnalizi is { } ai)
        {
            AltBaslik(govde, "Değerlendirme (yapay zekâ)", 2);
            Para(govde, ai.Ozet);
            foreach (var f in ai.Bulgular)
                Para(govde, $"• {f.Baslik}: {f.Ayrinti}");
            Para(govde, $"{ai.Model}. Yapay zekâ yorumudur; öğretim elemanınca değerlendirilmiştir.", kucuk: true);
        }
        if (iyilestirmeler.Count > 0)
        {
            AltBaslik(govde, "İyileştirme önerileri ve kararlar", 2);
            Tablo(govde, ["Öneri", "Dayanak", "Doğrulama", "Karar"], iyilestirmeler.Select(a => new[]
            {
                a.Metin, $"{a.CiktiKodu} {string.Join(",", a.SoruNumaralari)} {(a.TabanOrani is { } br ? $"({a.OranDayanagi ?? "ölçülen"} {P(br)})" : "")}".Trim(),
                a.Kaynak == "Instructor" ? "Öğretim elemanı" : a.Tutarli ? "Tutarlı" : $"Tutarsız: {a.DogrulamaNotu}",
                a.Durum switch { "Accepted" => "Kabul", "Edited" => "Düzenlenerek kabul", "Rejected" => "Red", "Own" => "Kendi değerlendirmesi", _ => "Bekliyor" }
                    + (a.KararNotu is { } dn ? $" — {dn}" : "")
            }).ToList());
        }
        if (r.Uyarilar.Count > 0)
        {
            AltBaslik(govde, "Uyarılar", 2);
            foreach (var w in r.Uyarilar)
                Para(govde, $"• {w}");
        }
    });

    public byte[] DonemRaporu(DonemRaporDto r, RaporUstBilgiDto? ustBilgi = null) => Kur(govde =>
    {
        var c = r.Ders;
        AltBaslik(govde, $"{c.Kod} - {c.Ad}", 2);
        AltBaslik(govde, "Dönem Analiz Raporu", 1);
        if (ustBilgi is not null)
            Reports.RaporBelgeCizicisi.KelimeUstBilgisi(govde, ustBilgi);
        Para(govde, $"{c.AkademikYil} {c.Donem} · {c.BolumAdi} · {c.FakulteAdi} · Not kuralları sürüm {r.KurallarSurumu}");
        Para(govde, "Değerlendirme planı: " + (c.Plan is { Count: > 0 } plan
            ? string.Join(" · ", plan.Select(p => $"{p.Tur} %{p.Agirlik}")) : $"Vize %{c.VizeAgirligi} · Final %{c.FinalAgirligi}"));
        Tablo(govde, ["Öğrenci", "Ağırlıklı ort.", "Medyan", "Std. sapma", "Başarılı", "Başarı oranı"],
            [[r.Ozet.OgrenciSayisi.ToString(), N(r.Ozet.AgirlikliOrtalama), N(r.Ozet.AgirlikliMedyan), N(r.Ozet.AgirlikliStdSapmaDev),
              r.Ozet.GecenSayi.ToString(), P(r.Ozet.BasariOrani)]]);
        AltBaslik(govde, "Harf dağılımı", 2);
        Tablo(govde, r.HarfDagilimi.Select(l => l.Harf).ToArray(), [r.HarfDagilimi.Select(l => l.Sayi.ToString()).ToArray()]);
        AltBaslik(govde, "Öğrenci notları", 2);
        Tablo(govde, ["No", "Ad soyad", "Vize", "Final", "Büt.", "Ağırlıklı", "Harf", "Durum"], r.Ogrenciler.Select(s => new[]
        {
            s.OgrenciNo, s.TamAd, N(s.Vize), N(s.Final), N(s.Butunleme), N(s.Agirlikli), s.Harf, s.Gecen ? "Başarılı" : "Başarısız"
        }).ToList());
        foreach (var w in r.Uyarilar)
            Para(govde, $"• {w}", kucuk: true);
    });

    // ---------- OpenXML yardımcıları ----------

    internal static byte[] Kur(Action<Body> doldurma)
    {
        using var akis = new MemoryStream();
        using (var belge = WordprocessingDocument.Create(akis, WordprocessingDocumentType.Document))
        {
            var ana = belge.AddMainDocumentPart();
            ana.Document = new Document(new Body());
            var govde = ana.Document.Body!;
            doldurma(govde);
            govde.Append(new SectionProperties(new PageMargin { Top = 1000, Bottom = 1000, Left = 900, Right = 900 }));
            ana.Document.Save();
        }
        return akis.ToArray();
    }

    internal static void AltBaslik(Body govde, string metin, int duzey) =>
        govde.Append(new Paragraph(new Run(new RunProperties(new Bold(), new FontSize { Val = duzey == 1 ? "32" : "24" }), new Text(metin))));

    internal static void Para(Body govde, string metin, bool kucuk = false) =>
        govde.Append(new Paragraph(new Run(kucuk ? new RunProperties(new FontSize { Val = "16" }) : new RunProperties(),
            new Text(metin) { Space = SpaceProcessingModeValues.Preserve })));

    internal static void Tablo(Body govde, string[] basliklar, IReadOnlyList<string[]> satirlar)
    {
        var tablo = new Table(new TableProperties(
            new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 4 }, new BottomBorder { Val = BorderValues.Single, Size = 4 },
                new LeftBorder { Val = BorderValues.Single, Size = 4 }, new RightBorder { Val = BorderValues.Single, Size = 4 },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 }, new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 }),
            new TableWidth { Type = TableWidthUnitValues.Pct, Width = "5000" }));
        tablo.Append(Satir(basliklar, kalin: true));
        foreach (var r in satirlar)
            tablo.Append(Satir(r, kalin: false));
        govde.Append(tablo);
        govde.Append(new Paragraph());
    }

    private static TableRow Satir(IEnumerable<string> hucreler, bool kalin) => new(hucreler.Select(c => new TableCell(new Paragraph(new Run(
        kalin ? new RunProperties(new Bold(), new FontSize { Val = "18" }) : new RunProperties(new FontSize { Val = "18" }),
        new Text(c ?? "") { Space = SpaceProcessingModeValues.Preserve })))));
}
