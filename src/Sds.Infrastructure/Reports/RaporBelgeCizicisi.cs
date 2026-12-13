using ClosedXML.Excel;
using DocumentFormat.OpenXml.Wordprocessing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Sds.Application.Reports;
using Sds.Infrastructure.Word;

namespace Sds.Infrastructure.Reports;

/// <summary>
/// 6.2 Biçimden bağımsız raporu (öğrenci performansı, ders öğrenme çıktısı, dönem, iyileştirme, bölüm/fakülte) PDF,
/// Excel ve Word'e dönüştürür. Her biçimde önce üst bilgi (yıl, dönem, bölüm, ders, öğretim elemanı, sınav türü, rapor
/// tarihi), sonra bölümler gelir; hücreler belgedeki metinlerin aynısıdır.
/// </summary>
internal sealed class RaporBelgeCizicisi : IRaporBelgeCizicisi
{
    static RaporBelgeCizicisi() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Pdf(RaporBelgesi d) => QuestPDF.Fluent.Document.Create(belge => belge.Page(sayfa =>
    {
        var genis = d.Bolumler.Any(s => s.Tablo is { Basliklar.Length: > 7 });
        sayfa.Size(genis ? PageSizes.A4.Landscape() : PageSizes.A4);
        sayfa.Margin(1.5f, Unit.Centimetre);
        sayfa.DefaultTextStyle(t => t.FontSize(9));
        sayfa.Header().Column(h =>
        {
            h.Item().Text(d.Baslik).FontSize(15).Bold();
            PdfUstBilgisi(h.Item(), d.UstBilgi);
        });
        sayfa.Content().PaddingTop(10).Column(sutun =>
        {
            sutun.Spacing(10);
            foreach (var s in d.Bolumler)
                sutun.Item().Column(c =>
                {
                    c.Spacing(4);
                    c.Item().Text(s.AltBaslik).FontSize(11.5f).Bold().FontColor(Colors.Blue.Darken3);
                    foreach (var p in s.Paragraflar)
                        c.Item().Text(p);
                    if (s.Tablo is { Basliklar.Length: > 0 } t)
                        c.Item().Table(tablo =>
                        {
                            tablo.ColumnsDefinition(sutunlar =>
                            {
                                foreach (var _ in t.Basliklar)
                                    sutunlar.RelativeColumn();
                            });
                            tablo.Header(hd =>
                            {
                                foreach (var baslik in t.Basliklar)
                                    hd.Cell().Background(Colors.Grey.Lighten3).Padding(3).Text(baslik).Bold().FontSize(8);
                            });
                            foreach (var satir in t.Satirlar)
                                foreach (var hucre in satir)
                                    tablo.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(hucre).FontSize(8);
                        });
                });
        });
        sayfa.Footer().AlignCenter().Text(t =>
        {
            t.Span("Sayfa ").FontSize(8);
            t.CurrentPageNumber().FontSize(8);
            t.Span(" / ").FontSize(8);
            t.TotalPages().FontSize(8);
        });
    })).GeneratePdf();

    /// <summary>PDF üst bilgi kutusu: iki sütunlu etiket–değer tablosu.</summary>
    internal static void PdfUstBilgisi(IContainer kapsayici, RaporUstBilgiDto ustBilgi) =>
        kapsayici.PaddingTop(4).PaddingBottom(4).Table(tablo =>
        {
            tablo.ColumnsDefinition(sutunlar =>
            {
                sutunlar.ConstantColumn(78);
                sutunlar.RelativeColumn();
                sutunlar.ConstantColumn(78);
                sutunlar.RelativeColumn();
            });
            foreach (var (etiket, value) in ustBilgi.Alanlar)
            {
                tablo.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(2).Text(etiket).FontSize(8).FontColor(Colors.Grey.Darken2);
                tablo.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(2).Text(value).FontSize(8.5f).Bold();
            }
            if (ustBilgi.Alanlar.Count % 2 == 1)
            {
                tablo.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2);
                tablo.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2);
            }
        });

    public byte[] Excel(RaporBelgesi d)
    {
        using var calismaKitabi = new XLWorkbook();
        var ws = calismaKitabi.AddWorksheet("Rapor");
        var genislik = Math.Max(2, d.Bolumler.Select(s => s.Tablo?.Basliklar.Length ?? 1).DefaultIfEmpty(2).Max());
        ws.Cell(1, 1).Value = d.Baslik;
        ws.Range(1, 1, 1, genislik).Merge().Style.Font.SetBold().Font.SetFontSize(14);
        var satir = ExcelUstBilgisi(ws, 3, d.UstBilgi) + 1;
        foreach (var s in d.Bolumler)
        {
            ws.Cell(satir, 1).Value = s.AltBaslik;
            var baslik = ws.Range(satir, 1, satir, genislik).Merge();
            baslik.Style.Fill.BackgroundColor = XLColor.FromHtml("#7f7f7f");
            baslik.Style.Font.FontColor = XLColor.White;
            baslik.Style.Font.Bold = true;
            satir++;
            foreach (var p in s.Paragraflar)
            {
                ws.Cell(satir, 1).Value = p;
                ws.Range(satir, 1, satir, genislik).Merge().Style.Alignment.WrapText = true;
                satir++;
            }
            if (s.Tablo is { Basliklar.Length: > 0 } t)
            {
                var baslangic = satir;
                for (var i = 0; i < t.Basliklar.Length; i++)
                    ws.Cell(satir, i + 1).Value = t.Basliklar[i];
                ws.Range(satir, 1, satir, t.Basliklar.Length).Style.Font.Bold = true;
                ws.Range(satir, 1, satir, t.Basliklar.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#e7e6e6");
                satir++;
                foreach (var r in t.Satirlar)
                {
                    for (var i = 0; i < r.Length; i++)
                        ws.Cell(satir, i + 1).SetValue(r[i]);
                    satir++;
                }
                var aralik = ws.Range(baslangic, 1, satir - 1, t.Basliklar.Length);
                aralik.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                aralik.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            }
            satir++;
        }
        ws.Columns().AdjustToContents(1, satir, 8, 60);
        using var akis = new MemoryStream();
        calismaKitabi.SaveAs(akis);
        return akis.ToArray();
    }

    /// <summary>Excel üst bilgisi: "Rapor üst bilgisi" başlığı ve etiket–değer satırları; sonraki boş satırı döner.</summary>
    internal static int ExcelUstBilgisi(IXLWorksheet ws, int satir, RaporUstBilgiDto ustBilgi, int sutun = 1)
    {
        ws.Cell(satir, sutun).Value = "Rapor üst bilgisi";
        ws.Cell(satir, sutun).Style.Font.Bold = true;
        satir++;
        var baslangic = satir;
        foreach (var (etiket, value) in ustBilgi.Alanlar)
        {
            ws.Cell(satir, sutun).Value = etiket;
            ws.Cell(satir, sutun).Style.Font.Bold = true;
            ws.Cell(satir, sutun + 1).SetValue(value);
            satir++;
        }
        var aralik = ws.Range(baslangic, sutun, satir - 1, sutun + 1);
        aralik.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        aralik.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        return satir;
    }

    public byte[] Kelime(RaporBelgesi d) => OpenXmlWordCizicisi.Kur(govde =>
    {
        OpenXmlWordCizicisi.AltBaslik(govde, d.Baslik, 1);
        KelimeUstBilgisi(govde, d.UstBilgi);
        foreach (var s in d.Bolumler)
        {
            OpenXmlWordCizicisi.AltBaslik(govde, s.AltBaslik, 2);
            foreach (var p in s.Paragraflar)
                OpenXmlWordCizicisi.Para(govde, p);
            if (s.Tablo is { Basliklar.Length: > 0 } t)
                OpenXmlWordCizicisi.Tablo(govde, t.Basliklar, t.Satirlar);
        }
    });

    /// <summary>Word üst bilgisi: etiket–değer tablosu.</summary>
    internal static void KelimeUstBilgisi(Body govde, RaporUstBilgiDto ustBilgi) =>
        OpenXmlWordCizicisi.Tablo(govde, ["Rapor üst bilgisi", ""], ustBilgi.Alanlar.Select(f => new[] { f.Etiket, f.Deger }).ToList());
}
