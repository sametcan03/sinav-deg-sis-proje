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
public sealed class OpenXmlWordRenderer : IWordReportRenderer
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private static string N(decimal? v) => v is { } x ? x.ToString("0.##", Tr) : "—";
    private static string P(decimal? v) => v is { } x ? $"%{N(x)}" : "—";

    public byte[] ExamReport(ExamReportDto r, IReadOnlyList<ImprovementDto> improvements, ReportHeaderDto? header = null) => Build(body =>
    {
        var e = r.Exam;
        Heading(body, $"{e.CourseCode} - {e.CourseName}", 2);
        Heading(body, $"{e.Name} — Sınav Analiz Raporu", 1);
        if (header is not null)
            Reports.ReportDocumentRenderer.WordHeader(body, header);
        Para(body, $"{e.AcademicYear} · {e.DepartmentName} · Sınav tarihi {e.ExamDate.ToString("d MMMM yyyy", Tr)} · {e.QuestionCount} soru · " +
                   $"{N(e.MaxScore)} puan · {e.StudentCount} öğrenci (girmeyen {e.AbsentCount})");

        Heading(body, "Genel durum", 2);
        Table(body, ["Ortalama", "Medyan", "Std. sapma", "En düşük / en yüksek", $"Başarı (≥{N(r.Summary.PassThreshold)})"],
            [[N(r.Summary.Mean), N(r.Summary.Median), N(r.Summary.StdDev), $"{N(r.Summary.Min)} / {N(r.Summary.Max)}", P(r.Summary.SuccessRate)]]);
        if (r.Reliability is { } rel)
            Para(body, $"Güvenirlik ({rel.Method}): " + (rel.Coefficient is { } c ? $"{N(c)} — {rel.Interpretation}" : rel.Interpretation));

        Heading(body, "Öğrenme çıktılarına göre başarı", 2);
        Table(body, ["Kod", "Kazanım", "Sorular", "Puan", "Başarı", "Öğrenci", "Eşik altı", "Düzey"],
            r.Outcomes.Select(o => new[] { o.Code, o.Description, string.Join(", ", o.QuestionNumbers), N(o.Points), P(o.SuccessRate),
                o.StudentCount == 0 ? "—" : o.StudentCount.ToString(), P(o.StudentsBelowThresholdRate), o.Level }).ToList());
        foreach (var o in r.Outcomes.Where(o => o.Contributions is { Count: > 0 }))
            Para(body, $"{o.Code} hesabı: " + string.Join(" + ", o.Contributions!.Select(c =>
                $"S{c.QuestionNumber} ({N(c.AttributedPoints)} puan{(c.Share < 100 ? $", pay %{N(c.Share)}" : "")}, ort. {N(c.AverageEarned)})")) +
                $" → {P(o.SuccessRate)}", small: true);
        if (r.OutcomeTotals is { MappedPoints: > 0 } t)
            Para(body, $"Çıktılara dağıtılan puan {N(t.AttributedPoints)} / eşleştirilen puan {N(t.MappedPoints)} (her soru bir kez sayılır) • " +
                       $"Genel çıktı başarısı {P(t.OverallSuccess)}");

        Heading(body, "Soru analizi", 2);
        Table(body, ["No", "Konu", "Kazanım", "Doğru", "Yanlış", "Boş", "Güçlük", "Ayırt edicilik", "Dağılım"],
            r.Questions.Select(q => new[]
            {
                q.Number.ToString(), q.Canceled ? "İptal" : q.Topic ?? "—", string.Join(", ", q.OutcomeCodes), P(q.CorrectRate), P(q.WrongRate),
                P(q.BlankRate), q.Difficulty is { } p ? $"{N(p)} {q.DifficultyLevel}" : q.DifficultyLevel ?? "—",
                q.Discrimination is { } d ? $"{N(d)} {q.DiscriminationLevel}" : q.DiscriminationLevel ?? "—",
                q.OptionRates is { } op ? string.Join(" ", op.Where(x => x.Value > 0).Select(x => $"{x.Key} {P(x.Value)}"))
                : q.ScoreBins is { } b ? string.Join(" ", b.Where(x => x.Count > 0).Select(x => $"{x.Label}:{x.Count}")) : ""
            }).ToList());

        if (r.AiAnalysis is { } ai)
        {
            Heading(body, "Değerlendirme (yapay zekâ)", 2);
            Para(body, ai.Summary);
            foreach (var f in ai.Findings)
                Para(body, $"• {f.Title}: {f.Detail}");
            Para(body, $"{ai.Model}. Yapay zekâ yorumudur; öğretim elemanınca değerlendirilmiştir.", small: true);
        }
        if (improvements.Count > 0)
        {
            Heading(body, "İyileştirme önerileri ve kararlar", 2);
            Table(body, ["Öneri", "Dayanak", "Doğrulama", "Karar"], improvements.Select(a => new[]
            {
                a.Text, $"{a.OutcomeCode} {string.Join(",", a.QuestionNumbers)} {(a.BaselineRate is { } br ? $"({a.RateBasis ?? "ölçülen"} {P(br)})" : "")}".Trim(),
                a.Source == "Instructor" ? "Öğretim elemanı" : a.Consistent ? "Tutarlı" : $"Tutarsız: {a.VerificationNote}",
                a.Status switch { "Accepted" => "Kabul", "Edited" => "Düzenlenerek kabul", "Rejected" => "Red", "Own" => "Kendi değerlendirmesi", _ => "Bekliyor" }
                    + (a.DecisionNote is { } dn ? $" — {dn}" : "")
            }).ToList());
        }
        if (r.Warnings.Count > 0)
        {
            Heading(body, "Uyarılar", 2);
            foreach (var w in r.Warnings)
                Para(body, $"• {w}");
        }
    });

    public byte[] TermReport(TermReportDto r, ReportHeaderDto? header = null) => Build(body =>
    {
        var c = r.Course;
        Heading(body, $"{c.Code} - {c.Name}", 2);
        Heading(body, "Dönem Analiz Raporu", 1);
        if (header is not null)
            Reports.ReportDocumentRenderer.WordHeader(body, header);
        Para(body, $"{c.AcademicYear} {c.Term} · {c.DepartmentName} · {c.FacultyName} · Not kuralları sürüm {r.RulesVersion}");
        Para(body, "Değerlendirme planı: " + (c.Plan is { Count: > 0 } plan
            ? string.Join(" · ", plan.Select(p => $"{p.Type} %{p.Weight}")) : $"Vize %{c.MidtermWeight} · Final %{c.FinalWeight}"));
        Table(body, ["Öğrenci", "Ağırlıklı ort.", "Medyan", "Std. sapma", "Başarılı", "Başarı oranı"],
            [[r.Summary.StudentCount.ToString(), N(r.Summary.WeightedMean), N(r.Summary.WeightedMedian), N(r.Summary.WeightedStdDev),
              r.Summary.PassedCount.ToString(), P(r.Summary.SuccessRate)]]);
        Heading(body, "Harf dağılımı", 2);
        Table(body, r.LetterDistribution.Select(l => l.Letter).ToArray(), [r.LetterDistribution.Select(l => l.Count.ToString()).ToArray()]);
        Heading(body, "Öğrenci notları", 2);
        Table(body, ["No", "Ad soyad", "Vize", "Final", "Büt.", "Ağırlıklı", "Harf", "Durum"], r.Students.Select(s => new[]
        {
            s.StudentNo, s.FullName, N(s.Midterm), N(s.Final), N(s.Makeup), N(s.Weighted), s.Letter, s.Passed ? "Başarılı" : "Başarısız"
        }).ToList());
        foreach (var w in r.Warnings)
            Para(body, $"• {w}", small: true);
    });

    // ---------- OpenXML yardımcıları ----------

    internal static byte[] Build(Action<Body> fill)
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = doc.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;
            fill(body);
            body.Append(new SectionProperties(new PageMargin { Top = 1000, Bottom = 1000, Left = 900, Right = 900 }));
            main.Document.Save();
        }
        return stream.ToArray();
    }

    internal static void Heading(Body body, string text, int level) =>
        body.Append(new Paragraph(new Run(new RunProperties(new Bold(), new FontSize { Val = level == 1 ? "32" : "24" }), new Text(text))));

    internal static void Para(Body body, string text, bool small = false) =>
        body.Append(new Paragraph(new Run(small ? new RunProperties(new FontSize { Val = "16" }) : new RunProperties(),
            new Text(text) { Space = SpaceProcessingModeValues.Preserve })));

    internal static void Table(Body body, string[] headers, IReadOnlyList<string[]> rows)
    {
        var table = new Table(new TableProperties(
            new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 4 }, new BottomBorder { Val = BorderValues.Single, Size = 4 },
                new LeftBorder { Val = BorderValues.Single, Size = 4 }, new RightBorder { Val = BorderValues.Single, Size = 4 },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 }, new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 }),
            new TableWidth { Type = TableWidthUnitValues.Pct, Width = "5000" }));
        table.Append(Row(headers, bold: true));
        foreach (var r in rows)
            table.Append(Row(r, bold: false));
        body.Append(table);
        body.Append(new Paragraph());
    }

    private static TableRow Row(IEnumerable<string> cells, bool bold) => new(cells.Select(c => new TableCell(new Paragraph(new Run(
        bold ? new RunProperties(new Bold(), new FontSize { Val = "18" }) : new RunProperties(new FontSize { Val = "18" }),
        new Text(c ?? "") { Space = SpaceProcessingModeValues.Preserve })))));
}
