using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Sds.Application.Abstractions;
using Sds.Application.Reports;

namespace Sds.Infrastructure.Reports;

/// <summary>
/// Sınav analiz raporunu QuestPDF ile A4 PDF'e dönüştürür (Community lisansı: bireyler, eğitim ve
/// yıllık geliri 1M USD altındaki kurumlar için ücretsiz).
/// </summary>
internal sealed class QuestPdfRaporCizicisi : IRaporPdfCizicisi
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    static QuestPdfRaporCizicisi() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Ciz(SinavRaporDto rapor, RaporUstBilgiDto? raporUstBilgisi = null) => Document.Create(belge =>
    {
        belge.Page(sayfa =>
        {
            sayfa.Size(PageSizes.A4);
            sayfa.Margin(1.5f, Unit.Centimetre);
            sayfa.DefaultTextStyle(t => t.FontSize(9.5f));

            sayfa.Header().Column(ustBilgi =>
            {
                ustBilgi.Item().Text($"{rapor.Sinav.DersKodu} - {rapor.Sinav.DersAdi}").FontSize(10).FontColor(Colors.Grey.Darken1);
                ustBilgi.Item().Text($"{rapor.Sinav.Ad} — Sınav Analiz Raporu").FontSize(16).Bold();
                if (raporUstBilgisi is not null)
                    RaporBelgeCizicisi.PdfUstBilgisi(ustBilgi.Item(), raporUstBilgisi);
                ustBilgi.Item().PaddingBottom(6).Text(
                    $"Sınav tarihi: {rapor.Sinav.SinavTarihi.ToString("d MMMM yyyy", Tr)}  •  {rapor.Sinav.SoruSayisi} soru  •  " +
                    $"{N(rapor.Sinav.EnFazlaPuan)} puan  •  {rapor.Sinav.OgrenciSayisi} öğrenci").FontSize(9).FontColor(Colors.Grey.Darken1);
                ustBilgi.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
            });

            sayfa.Content().PaddingTop(10).Column(sutun =>
            {
                sutun.Spacing(12);
                Ozet(sutun.Item(), rapor.Ozet);
                if (rapor.Guvenirlik is { } rel)
                    sutun.Item().Text($"Güvenirlik ({rel.Yontem}): " + (rel.Katsayi is { } c ? $"{N(c)} — {rel.Yorum}" : rel.Yorum)
                        + $" ({rel.OgeSayisi} soru, {rel.OgrenciSayisi} öğrenci)").FontSize(9);
                // §10 Öğretim elemanının genel değerlendirmesi varsa yapay zekâ yorumunun yerine o basılır.
                if (rapor.GenelDegerlendirme is { } gd)
                    Kisim(sutun.Item(), "Sınavın genel değerlendirmesi", c => c.Item().Text(gd.Metin));
                else if (rapor.AiAnalizi is { } ai)
                    Analiz(sutun.Item(), ai);
                Ciktilar(sutun.Item(), rapor.Ciktilar);
                if (rapor.CiktiToplamlari is { EslenenPuan: > 0 } toplamlar)
                    sutun.Item().Text($"Çıktılara dağıtılan puan {N(toplamlar.AtfedilenPuan)} / eşleştirilen puan {N(toplamlar.EslenenPuan)} " +
                        $"(her soru bir kez sayılır) • Genel çıktı başarısı " + (toplamlar.GenelBasari is { } os ? $"%{N(os)}" : "—")).FontSize(9);
                if (rapor.Konular.Count > 0)
                    Konular(sutun.Item(), rapor.Konular);
                Sorular(sutun.Item(), rapor.Sorular);
                Kisim(sutun.Item(), "Puan dağılımı", c => c.Item().Svg(SvgGrafikleri.Histogram(rapor.PuanDagilimi)));
                if (rapor.Uyarilar.Count > 0)
                    Kisim(sutun.Item(), "Uyarılar", c =>
                    {
                        foreach (var w in rapor.Uyarilar)
                            c.Item().Text($"• {w}").FontColor(Colors.Orange.Darken3);
                    });
            });

            sayfa.Footer().AlignCenter().Text(t =>
            {
                t.Span("Sayfa ").FontSize(8);
                t.CurrentPageNumber().FontSize(8);
                t.Span(" / ").FontSize(8);
                t.TotalPages().FontSize(8);
            });
        });
    }).GeneratePdf();

    private static void Ozet(IContainer kapsayici, PuanOzetDto s) => Kisim(kapsayici, "Genel durum", c =>
        c.Item().Row(satir =>
        {
            Istatistik(satir.RelativeItem(), "Ortalama", N(s.Ortalama));
            Istatistik(satir.RelativeItem(), "Medyan", N(s.Medyan));
            Istatistik(satir.RelativeItem(), "Std. sapma", N(s.StdSapmaDev));
            Istatistik(satir.RelativeItem(), "En düşük / en yüksek", $"{N(s.EnAz)} / {N(s.EnFazla)}");
            Istatistik(satir.RelativeItem(), $"Başarı (≥{N(s.GecmeEsigi)})", $"%{N(s.BasariOrani)}");
        }));

    private static void Analiz(IContainer kapsayici, AiAnalizDto ai) => Kisim(kapsayici, "Değerlendirme (yapay zeka)", c =>
    {
        c.Item().Text(ai.Ozet);
        foreach (var f in ai.Bulgular)
            c.Item().PaddingLeft(6).Text(t =>
            {
                t.Span($"• {f.Baslik}: ").Bold();
                t.Span(f.Ayrinti);
            });
        if (ai.Tavsiyeler.Count > 0)
        {
            c.Item().PaddingTop(4).Text("Öneriler").Bold();
            foreach (var r in ai.Tavsiyeler)
                c.Item().PaddingLeft(6).Text($"• {r}");
        }
        c.Item().Text($"{ai.Model} — {ai.OlusturmaZamani.ToLocalTime().ToString("g", Tr)}. Yapay zeka yorumudur; öğretim üyesince değerlendirilmelidir.")
            .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
    });

    private static void Ciktilar(IContainer kapsayici, List<CiktiIstatistikDto> ciktilar) => Kisim(kapsayici, "Öğrenme çıktılarına göre başarı", c =>
    {
        if (ciktilar.Count == 0)
        {
            c.Item().Text("Dersin öğrenme çıktıları girilmemiş.").FontColor(Colors.Grey.Darken1);
            return;
        }
        c.Item().Svg(SvgGrafikleri.CiktiCubuklari(ciktilar));
        c.Item().Table(tablo =>
        {
            tablo.ColumnsDefinition(sutunlar =>
            {
                sutunlar.ConstantColumn(38);
                sutunlar.RelativeColumn(4);
                sutunlar.RelativeColumn(1.4f);
                sutunlar.ConstantColumn(48);
                sutunlar.ConstantColumn(40);
                sutunlar.ConstantColumn(52);
                sutunlar.RelativeColumn(2.2f);
            });
            UstBilgi(tablo, "Kod", "Kazanım", "Sorular", "Başarı", "Öğrenci", $"%{N(ciktilar.FirstOrDefault()?.Esik ?? 50)} altı", "En zayıf sorular");
            foreach (var o in ciktilar)
            {
                Hucre(tablo).Text(o.Kod).Bold();
                Hucre(tablo).Text(o.Aciklama);
                Hucre(tablo).Text(o.SoruNumaralari.Count == 0 ? "—" : string.Join(", ", o.SoruNumaralari));
                Hucre(tablo).Text(o.BasariOrani is { } r ? $"%{N(r)}" : o.Duzey).FontColor(SvgGrafikleri.Renk(o.BasariOrani));
                Hucre(tablo).Text(o.OgrenciSayisi == 0 ? "—" : o.OgrenciSayisi.ToString(Tr));
                Hucre(tablo).Text(o.EsikOraniAltindaOgrenciler is { } b ? $"%{N(b)}" : "—");
                Hucre(tablo).Text(string.Join(", ", o.EnZayifSorular.Select(w => $"{w.Numara} (%{N(w.YanlisVeyaBosOran)})")));
            }
        });
    });

    private static void Konular(IContainer kapsayici, List<KonuIstatistikDto> konular) => Kisim(kapsayici, "Konulara göre başarı", c =>
        c.Item().Table(tablo =>
        {
            tablo.ColumnsDefinition(sutunlar =>
            {
                sutunlar.RelativeColumn(4);
                sutunlar.RelativeColumn(2);
                sutunlar.ConstantColumn(60);
            });
            UstBilgi(tablo, "Konu", "Sorular", "Başarı");
            foreach (var t in konular)
            {
                Hucre(tablo).Text(t.Konu);
                Hucre(tablo).Text(string.Join(", ", t.SoruNumaralari));
                Hucre(tablo).Text($"%{N(t.BasariOrani)}").FontColor(SvgGrafikleri.Renk(t.BasariOrani));
            }
        }));

    private static void Sorular(IContainer kapsayici, List<SoruIstatistikDto> sorular) => Kisim(kapsayici, "Soru analizi", c =>
    {
        c.Item().Text("Doğru cevap oranı (%)").FontSize(8.5f).FontColor(Colors.Grey.Darken1);
        c.Item().Svg(SvgGrafikleri.SoruCubuklari(sorular));
        c.Item().Table(tablo =>
        {
            tablo.ColumnsDefinition(sutunlar =>
            {
                sutunlar.ConstantColumn(26);
                sutunlar.RelativeColumn(3);
                sutunlar.RelativeColumn(1.4f);
                sutunlar.ConstantColumn(42);
                sutunlar.ConstantColumn(42);
                sutunlar.ConstantColumn(36);
                sutunlar.ConstantColumn(60);
                sutunlar.ConstantColumn(44);
                sutunlar.ConstantColumn(44);
            });
            UstBilgi(tablo, "No", "Konu", "Kazanım", "Doğru", "Yanlış", "Boş", "Sık yanlış", "Güçlük", "Ayırt.");
            foreach (var q in sorular)
            {
                Hucre(tablo).Text(q.Numara.ToString(Tr)).Bold();
                Hucre(tablo).Text(q.Iptal ? "İptal edildi" : q.Konu ?? "—");
                Hucre(tablo).Text(q.CiktiKodlari.Count == 0 ? "—" : string.Join(", ", q.CiktiKodlari));
                Hucre(tablo).Text(q.Iptal ? "—" : $"%{N(q.DogruOran)}").FontColor(q.Iptal ? Colors.Grey.Medium : SvgGrafikleri.Renk(q.DogruOran));
                Hucre(tablo).Text(q.Iptal ? "—" : $"%{N(q.YanlisOran)}");
                Hucre(tablo).Text(q.Iptal ? "—" : $"%{N(q.BosOran)}");
                Hucre(tablo).Text(q.EnCokOrtakYanlisSecenek is { } o ? $"{o} (%{N(q.EnCokOrtakYanlisOran)})" : "—");
                Hucre(tablo).Text(q.Iptal ? "—" : q.Gucluk is { } p ? N(p) : "Yetersiz veri");
                Hucre(tablo).Text(q.Iptal ? "—" : q.AyirtEdicilik is { } d ? N(d) : "Yetersiz veri")
                    .FontColor(q.AyirtEdicilik < 0.2m ? Colors.Red.Darken2 : Colors.Black);
            }
        });
        c.Item().Text("Güçlük p: doğru cevaplayanların oranı (0,40–0,59 orta). Ayırt edicilik: üst ve alt %27'lik grupların doğru oranı " +
                      "farkı; 0,30 üstü iyi, 0,20 altı zayıf, negatif sorunlu. İkisi de en az 10 öğrenciyle hesaplanır.")
            .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
    });

    // ---------- Yardımcılar ----------

    // Başlık sayfa sonunda tek başına kalmasın: yer azsa bölüm sonraki sayfadan başlar.
    private static void Kisim(IContainer kapsayici, string baslik, Action<ColumnDescriptor> icerik) =>
        kapsayici.EnsureSpace(160).Column(c =>
        {
            c.Spacing(5);
            c.Item().Text(baslik).FontSize(12).Bold().FontColor(Colors.Blue.Darken3);
            icerik(c);
        });

    private static void Istatistik(IContainer kapsayici, string etiket, string value) =>
        kapsayici.Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Column(c =>
        {
            c.Item().Text(etiket).FontSize(7.5f).FontColor(Colors.Grey.Darken1);
            c.Item().Text(value).FontSize(12).Bold();
        });

    private static void UstBilgi(TableDescriptor tablo, params string[] basliklar) =>
        tablo.Header(h =>
        {
            foreach (var baslik in basliklar)
                h.Cell().Background(Colors.Grey.Lighten3).Padding(3).Text(baslik).Bold().FontSize(8.5f);
        });

    private static IContainer Hucre(TableDescriptor tablo) =>
        tablo.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3);

    private static string N(decimal value) => value.ToString("0.##", Tr);
}
