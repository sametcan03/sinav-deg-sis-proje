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
internal sealed class QuestPdfReportRenderer : IReportPdfRenderer
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    static QuestPdfReportRenderer() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Render(ExamReportDto report, ReportHeaderDto? reportHeader = null) => Document.Create(document =>
    {
        document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(1.5f, Unit.Centimetre);
            page.DefaultTextStyle(t => t.FontSize(9.5f));

            page.Header().Column(header =>
            {
                header.Item().Text($"{report.Exam.CourseCode} - {report.Exam.CourseName}").FontSize(10).FontColor(Colors.Grey.Darken1);
                header.Item().Text($"{report.Exam.Name} — Sınav Analiz Raporu").FontSize(16).Bold();
                if (reportHeader is not null)
                    ReportDocumentRenderer.PdfHeader(header.Item(), reportHeader);
                header.Item().PaddingBottom(6).Text(
                    $"Sınav tarihi: {report.Exam.ExamDate.ToString("d MMMM yyyy", Tr)}  •  {report.Exam.QuestionCount} soru  •  " +
                    $"{N(report.Exam.MaxScore)} puan  •  {report.Exam.StudentCount} öğrenci").FontSize(9).FontColor(Colors.Grey.Darken1);
                header.Item().LineHorizontal(0.5f).LineColor(Colors.Grey.Lighten1);
            });

            page.Content().PaddingTop(10).Column(col =>
            {
                col.Spacing(12);
                Summary(col.Item(), report.Summary);
                if (report.Reliability is { } rel)
                    col.Item().Text($"Güvenirlik ({rel.Method}): " + (rel.Coefficient is { } c ? $"{N(c)} — {rel.Interpretation}" : rel.Interpretation)
                        + $" ({rel.ItemCount} soru, {rel.StudentCount} öğrenci)").FontSize(9);
                if (report.AiAnalysis is { } ai)
                    Analysis(col.Item(), ai);
                Outcomes(col.Item(), report.Outcomes);
                if (report.OutcomeTotals is { MappedPoints: > 0 } totals)
                    col.Item().Text($"Çıktılara dağıtılan puan {N(totals.AttributedPoints)} / eşleştirilen puan {N(totals.MappedPoints)} " +
                        $"(her soru bir kez sayılır) • Genel çıktı başarısı " + (totals.OverallSuccess is { } os ? $"%{N(os)}" : "—")).FontSize(9);
                if (report.Topics.Count > 0)
                    Topics(col.Item(), report.Topics);
                Questions(col.Item(), report.Questions);
                Section(col.Item(), "Puan dağılımı", c => c.Item().Svg(SvgCharts.Histogram(report.ScoreDistribution)));
                if (report.Warnings.Count > 0)
                    Section(col.Item(), "Uyarılar", c =>
                    {
                        foreach (var w in report.Warnings)
                            c.Item().Text($"• {w}").FontColor(Colors.Orange.Darken3);
                    });
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.Span("Sayfa ").FontSize(8);
                t.CurrentPageNumber().FontSize(8);
                t.Span(" / ").FontSize(8);
                t.TotalPages().FontSize(8);
            });
        });
    }).GeneratePdf();

    private static void Summary(IContainer container, ScoreSummaryDto s) => Section(container, "Genel durum", c =>
        c.Item().Row(row =>
        {
            Stat(row.RelativeItem(), "Ortalama", N(s.Mean));
            Stat(row.RelativeItem(), "Medyan", N(s.Median));
            Stat(row.RelativeItem(), "Std. sapma", N(s.StdDev));
            Stat(row.RelativeItem(), "En düşük / en yüksek", $"{N(s.Min)} / {N(s.Max)}");
            Stat(row.RelativeItem(), $"Başarı (≥{N(s.PassThreshold)})", $"%{N(s.SuccessRate)}");
        }));

    private static void Analysis(IContainer container, AiAnalysisDto ai) => Section(container, "Değerlendirme (yapay zeka)", c =>
    {
        c.Item().Text(ai.Summary);
        foreach (var f in ai.Findings)
            c.Item().PaddingLeft(6).Text(t =>
            {
                t.Span($"• {f.Title}: ").Bold();
                t.Span(f.Detail);
            });
        if (ai.Recommendations.Count > 0)
        {
            c.Item().PaddingTop(4).Text("Öneriler").Bold();
            foreach (var r in ai.Recommendations)
                c.Item().PaddingLeft(6).Text($"• {r}");
        }
        c.Item().Text($"{ai.Model} — {ai.CreatedAt.ToLocalTime().ToString("g", Tr)}. Yapay zeka yorumudur; öğretim üyesince değerlendirilmelidir.")
            .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
    });

    private static void Outcomes(IContainer container, List<OutcomeStatDto> outcomes) => Section(container, "Öğrenme çıktılarına göre başarı", c =>
    {
        if (outcomes.Count == 0)
        {
            c.Item().Text("Dersin öğrenme çıktıları girilmemiş.").FontColor(Colors.Grey.Darken1);
            return;
        }
        c.Item().Svg(SvgCharts.OutcomeBars(outcomes));
        c.Item().Table(table =>
        {
            table.ColumnsDefinition(cols =>
            {
                cols.ConstantColumn(38);
                cols.RelativeColumn(4);
                cols.RelativeColumn(1.4f);
                cols.ConstantColumn(48);
                cols.ConstantColumn(40);
                cols.ConstantColumn(52);
                cols.RelativeColumn(2.2f);
            });
            Header(table, "Kod", "Kazanım", "Sorular", "Başarı", "Öğrenci", $"%{N(outcomes.FirstOrDefault()?.Threshold ?? 50)} altı", "En zayıf sorular");
            foreach (var o in outcomes)
            {
                Cell(table).Text(o.Code).Bold();
                Cell(table).Text(o.Description);
                Cell(table).Text(o.QuestionNumbers.Count == 0 ? "—" : string.Join(", ", o.QuestionNumbers));
                Cell(table).Text(o.SuccessRate is { } r ? $"%{N(r)}" : o.Level).FontColor(SvgCharts.Color(o.SuccessRate));
                Cell(table).Text(o.StudentCount == 0 ? "—" : o.StudentCount.ToString(Tr));
                Cell(table).Text(o.StudentsBelowThresholdRate is { } b ? $"%{N(b)}" : "—");
                Cell(table).Text(string.Join(", ", o.WeakestQuestions.Select(w => $"{w.Number} (%{N(w.WrongOrBlankRate)})")));
            }
        });
    });

    private static void Topics(IContainer container, List<TopicStatDto> topics) => Section(container, "Konulara göre başarı", c =>
        c.Item().Table(table =>
        {
            table.ColumnsDefinition(cols =>
            {
                cols.RelativeColumn(4);
                cols.RelativeColumn(2);
                cols.ConstantColumn(60);
            });
            Header(table, "Konu", "Sorular", "Başarı");
            foreach (var t in topics)
            {
                Cell(table).Text(t.Topic);
                Cell(table).Text(string.Join(", ", t.QuestionNumbers));
                Cell(table).Text($"%{N(t.SuccessRate)}").FontColor(SvgCharts.Color(t.SuccessRate));
            }
        }));

    private static void Questions(IContainer container, List<QuestionStatDto> questions) => Section(container, "Soru analizi", c =>
    {
        c.Item().Text("Doğru cevap oranı (%)").FontSize(8.5f).FontColor(Colors.Grey.Darken1);
        c.Item().Svg(SvgCharts.QuestionBars(questions));
        c.Item().Table(table =>
        {
            table.ColumnsDefinition(cols =>
            {
                cols.ConstantColumn(26);
                cols.RelativeColumn(3);
                cols.RelativeColumn(1.4f);
                cols.ConstantColumn(42);
                cols.ConstantColumn(42);
                cols.ConstantColumn(36);
                cols.ConstantColumn(60);
                cols.ConstantColumn(44);
                cols.ConstantColumn(44);
            });
            Header(table, "No", "Konu", "Kazanım", "Doğru", "Yanlış", "Boş", "Sık yanlış", "Güçlük", "Ayırt.");
            foreach (var q in questions)
            {
                Cell(table).Text(q.Number.ToString(Tr)).Bold();
                Cell(table).Text(q.Canceled ? "İptal edildi" : q.Topic ?? "—");
                Cell(table).Text(q.OutcomeCodes.Count == 0 ? "—" : string.Join(", ", q.OutcomeCodes));
                Cell(table).Text(q.Canceled ? "—" : $"%{N(q.CorrectRate)}").FontColor(q.Canceled ? Colors.Grey.Medium : SvgCharts.Color(q.CorrectRate));
                Cell(table).Text(q.Canceled ? "—" : $"%{N(q.WrongRate)}");
                Cell(table).Text(q.Canceled ? "—" : $"%{N(q.BlankRate)}");
                Cell(table).Text(q.MostCommonWrongOption is { } o ? $"{o} (%{N(q.MostCommonWrongRate)})" : "—");
                Cell(table).Text(q.Canceled ? "—" : q.Difficulty is { } p ? N(p) : "Yetersiz veri");
                Cell(table).Text(q.Canceled ? "—" : q.Discrimination is { } d ? N(d) : "Yetersiz veri")
                    .FontColor(q.Discrimination < 0.2m ? Colors.Red.Darken2 : Colors.Black);
            }
        });
        c.Item().Text("Güçlük p: doğru cevaplayanların oranı (0,40–0,59 orta). Ayırt edicilik: üst ve alt %27'lik grupların doğru oranı " +
                      "farkı; 0,30 üstü iyi, 0,20 altı zayıf, negatif sorunlu. İkisi de en az 10 öğrenciyle hesaplanır.")
            .FontSize(7.5f).FontColor(Colors.Grey.Darken1);
    });

    // ---------- Yardımcılar ----------

    // Başlık sayfa sonunda tek başına kalmasın: yer azsa bölüm sonraki sayfadan başlar.
    private static void Section(IContainer container, string title, Action<ColumnDescriptor> content) =>
        container.EnsureSpace(160).Column(c =>
        {
            c.Spacing(5);
            c.Item().Text(title).FontSize(12).Bold().FontColor(Colors.Blue.Darken3);
            content(c);
        });

    private static void Stat(IContainer container, string label, string value) =>
        container.Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Column(c =>
        {
            c.Item().Text(label).FontSize(7.5f).FontColor(Colors.Grey.Darken1);
            c.Item().Text(value).FontSize(12).Bold();
        });

    private static void Header(TableDescriptor table, params string[] titles) =>
        table.Header(h =>
        {
            foreach (var title in titles)
                h.Cell().Background(Colors.Grey.Lighten3).Padding(3).Text(title).Bold().FontSize(8.5f);
        });

    private static IContainer Cell(TableDescriptor table) =>
        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3);

    private static string N(decimal value) => value.ToString("0.##", Tr);
}
