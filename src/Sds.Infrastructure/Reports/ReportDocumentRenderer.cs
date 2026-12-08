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
internal sealed class ReportDocumentRenderer : IReportDocumentRenderer
{
    static ReportDocumentRenderer() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Pdf(ReportDocument d) => QuestPDF.Fluent.Document.Create(document => document.Page(page =>
    {
        var wide = d.Sections.Any(s => s.Table is { Headers.Length: > 7 });
        page.Size(wide ? PageSizes.A4.Landscape() : PageSizes.A4);
        page.Margin(1.5f, Unit.Centimetre);
        page.DefaultTextStyle(t => t.FontSize(9));
        page.Header().Column(h =>
        {
            h.Item().Text(d.Title).FontSize(15).Bold();
            PdfHeader(h.Item(), d.Header);
        });
        page.Content().PaddingTop(10).Column(col =>
        {
            col.Spacing(10);
            foreach (var s in d.Sections)
                col.Item().Column(c =>
                {
                    c.Spacing(4);
                    c.Item().Text(s.Heading).FontSize(11.5f).Bold().FontColor(Colors.Blue.Darken3);
                    foreach (var p in s.Paragraphs)
                        c.Item().Text(p);
                    if (s.Table is { Headers.Length: > 0 } t)
                        c.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                foreach (var _ in t.Headers)
                                    cols.RelativeColumn();
                            });
                            table.Header(hd =>
                            {
                                foreach (var title in t.Headers)
                                    hd.Cell().Background(Colors.Grey.Lighten3).Padding(3).Text(title).Bold().FontSize(8);
                            });
                            foreach (var row in t.Rows)
                                foreach (var cell in row)
                                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3).Text(cell).FontSize(8);
                        });
                });
        });
        page.Footer().AlignCenter().Text(t =>
        {
            t.Span("Sayfa ").FontSize(8);
            t.CurrentPageNumber().FontSize(8);
            t.Span(" / ").FontSize(8);
            t.TotalPages().FontSize(8);
        });
    })).GeneratePdf();

    /// <summary>PDF üst bilgi kutusu: iki sütunlu etiket–değer tablosu.</summary>
    internal static void PdfHeader(IContainer container, ReportHeaderDto header) =>
        container.PaddingTop(4).PaddingBottom(4).Table(table =>
        {
            table.ColumnsDefinition(cols =>
            {
                cols.ConstantColumn(78);
                cols.RelativeColumn();
                cols.ConstantColumn(78);
                cols.RelativeColumn();
            });
            foreach (var (label, value) in header.Fields)
            {
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(2).Text(label).FontSize(8).FontColor(Colors.Grey.Darken2);
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(2).Text(value).FontSize(8.5f).Bold();
            }
            if (header.Fields.Count % 2 == 1)
            {
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2);
                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2);
            }
        });

    public byte[] Excel(ReportDocument d)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.AddWorksheet("Rapor");
        var width = Math.Max(2, d.Sections.Select(s => s.Table?.Headers.Length ?? 1).DefaultIfEmpty(2).Max());
        ws.Cell(1, 1).Value = d.Title;
        ws.Range(1, 1, 1, width).Merge().Style.Font.SetBold().Font.SetFontSize(14);
        var row = ExcelHeader(ws, 3, d.Header) + 1;
        foreach (var s in d.Sections)
        {
            ws.Cell(row, 1).Value = s.Heading;
            var title = ws.Range(row, 1, row, width).Merge();
            title.Style.Fill.BackgroundColor = XLColor.FromHtml("#7f7f7f");
            title.Style.Font.FontColor = XLColor.White;
            title.Style.Font.Bold = true;
            row++;
            foreach (var p in s.Paragraphs)
            {
                ws.Cell(row, 1).Value = p;
                ws.Range(row, 1, row, width).Merge().Style.Alignment.WrapText = true;
                row++;
            }
            if (s.Table is { Headers.Length: > 0 } t)
            {
                var start = row;
                for (var i = 0; i < t.Headers.Length; i++)
                    ws.Cell(row, i + 1).Value = t.Headers[i];
                ws.Range(row, 1, row, t.Headers.Length).Style.Font.Bold = true;
                ws.Range(row, 1, row, t.Headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#e7e6e6");
                row++;
                foreach (var r in t.Rows)
                {
                    for (var i = 0; i < r.Length; i++)
                        ws.Cell(row, i + 1).SetValue(r[i]);
                    row++;
                }
                var range = ws.Range(start, 1, row - 1, t.Headers.Length);
                range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            }
            row++;
        }
        ws.Columns().AdjustToContents(1, row, 8, 60);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>Excel üst bilgisi: "Rapor üst bilgisi" başlığı ve etiket–değer satırları; sonraki boş satırı döner.</summary>
    internal static int ExcelHeader(IXLWorksheet ws, int row, ReportHeaderDto header, int column = 1)
    {
        ws.Cell(row, column).Value = "Rapor üst bilgisi";
        ws.Cell(row, column).Style.Font.Bold = true;
        row++;
        var start = row;
        foreach (var (label, value) in header.Fields)
        {
            ws.Cell(row, column).Value = label;
            ws.Cell(row, column).Style.Font.Bold = true;
            ws.Cell(row, column + 1).SetValue(value);
            row++;
        }
        var range = ws.Range(start, column, row - 1, column + 1);
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        return row;
    }

    public byte[] Word(ReportDocument d) => OpenXmlWordRenderer.Build(body =>
    {
        OpenXmlWordRenderer.Heading(body, d.Title, 1);
        WordHeader(body, d.Header);
        foreach (var s in d.Sections)
        {
            OpenXmlWordRenderer.Heading(body, s.Heading, 2);
            foreach (var p in s.Paragraphs)
                OpenXmlWordRenderer.Para(body, p);
            if (s.Table is { Headers.Length: > 0 } t)
                OpenXmlWordRenderer.Table(body, t.Headers, t.Rows);
        }
    });

    /// <summary>Word üst bilgisi: etiket–değer tablosu.</summary>
    internal static void WordHeader(Body body, ReportHeaderDto header) =>
        OpenXmlWordRenderer.Table(body, ["Rapor üst bilgisi", ""], header.Fields.Select(f => new[] { f.Label, f.Value }).ToList());
}
