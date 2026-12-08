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
public record ReportHeaderDto(
    string AcademicYear, string Term, string Department, string Course, string Instructors, string ExamType, DateTime ReportDate,
    string? Faculty = null)
{
    public const string DateFormat = "dd.MM.yyyy HH:mm";

    public IReadOnlyList<(string Label, string Value)> Fields =>
    [
        ("Akademik yıl", AcademicYear), ("Dönem", Term), ("Bölüm", Department), ("Ders", Course),
        ("Öğretim elemanı", Instructors), ("Sınav türü", ExamType),
        ("Rapor tarihi", ReportDate.ToString(DateFormat, ReportFormat.Tr))
    ];
}

/// <summary>Biçimden bağımsız rapor: başlık, üst bilgi ve bölümler (paragraf ve tablo). PDF, Excel ve Word aynı belgeden üretilir.</summary>
public record ReportDocument(string Title, string FileStem, ReportHeaderDto Header, List<ReportSection> Sections);

public record ReportSection(string Heading, List<string> Paragraphs, ReportTable? Table = null);

public record ReportTable(string[] Headers, List<string[]> Rows);

/// <summary>Raporlarda ekranla aynı sayı biçimi: "58,8", "%58,8", boşsa "—".</summary>
public static class ReportFormat
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static string N(decimal value) => value.ToString("0.##", Tr);
    public static string N(decimal? value) => value is { } v ? N(v) : "—";
    public static string Pct(decimal? value) => value is { } v ? $"%{N(v)}" : "—";

    public static string Season(string term) => term switch
    {
        nameof(Core.Enums.Term.Fall) => "Güz",
        nameof(Core.Enums.Term.Spring) => "Bahar",
        nameof(Core.Enums.Term.Summer) => "Yaz",
        _ => term
    };

    public static string ExamType(string type) => Enum.TryParse<ExamType>(type, out var t) ? AssessmentPlan.Name(t) : type;

    /// <summary>Rapor tarihi Türkiye saatiyle.</summary>
    public static DateTime Now()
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
public interface IReportDocumentRenderer
{
    byte[] Pdf(ReportDocument document);
    byte[] Excel(ReportDocument document);
    byte[] Word(ReportDocument document);
}

/// <summary>
/// 6.2 Rapor üst bilgisini veritabanından kurar. Erişim denetimi raporu üreten serviste yapılır; burası yalnız raporun
/// zaten görülebildiği sınav ya da ders için çağrılır.
/// </summary>
public class ReportHeaderService(IAppDbContext db)
{
    public async Task<ReportHeaderDto> ExamAsync(Guid examId, CancellationToken ct)
    {
        var exam = await db.Exams.AsNoTracking().Where(e => e.Id == examId).Select(e => new { e.CourseId, e.Type, e.Name })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Sınav bulunamadı.");
        return await CourseAsync(exam.CourseId, $"{AssessmentPlan.Name(exam.Type)} ({exam.Name})", ct);
    }

    /// <param name="examType">Dönem raporlarında dersin bütün sınav türleri yazılır.</param>
    public async Task<ReportHeaderDto> CourseAsync(Guid courseId, string? examType, CancellationToken ct)
    {
        var c = await db.Courses.AsNoTracking().Where(x => x.Id == courseId)
            .Select(x => new
            {
                x.Code, x.Name, x.AcademicTerm.Year, x.AcademicTerm.Season, Department = x.Department.Name, Faculty = x.Department.Faculty.Name
            })
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Ders bulunamadı.");
        var instructors = await db.CourseInstructors.AsNoTracking().Where(i => i.CourseId == courseId)
            .Join(db.Users, i => i.UserId, u => u.Id, (i, u) => new { i.Role, u.FullName })
            .OrderBy(i => i.Role).ThenBy(i => i.FullName).Select(i => i.FullName).ToListAsync(ct);
        if (examType is null)
        {
            var types = await db.Exams.AsNoTracking().Where(e => e.CourseId == courseId).Select(e => e.Type).Distinct().ToListAsync(ct);
            examType = types.Count == 0 ? "—" : string.Join(", ", types.Order().Select(AssessmentPlan.Name));
        }
        return new ReportHeaderDto(c.Year, ReportFormat.Season(c.Season.ToString()), c.Department, $"{c.Code} - {c.Name}",
            instructors.Count == 0 ? "—" : string.Join(", ", instructors), examType, ReportFormat.Now(), c.Faculty);
    }

    /// <summary>Bölüm/fakülte raporu: ders ve öğretim elemanı satırlarda; üst bilgide kapsam yazılır.</summary>
    public static ReportHeaderDto Organization(OrganizationReportDto r) => new(r.AcademicYear, r.Term,
        r.Department ?? $"{r.Faculty} (bütün bölümler)", $"Bütün dersler ({r.Courses.Count})", "Derslerin öğretim elemanları (tabloda)",
        "Bütün sınavlar", ReportFormat.Now(), r.Faculty);
}

/// <summary>6.2 Ekrandaki raporlardan biçimden bağımsız belge kurar; her tablo ekrandaki tabloyla aynı sütun ve değerleri taşır.</summary>
public static class ReportDocuments
{
    private static string N(decimal? v) => ReportFormat.N(v);
    private static string P(decimal? v) => ReportFormat.Pct(v);

    /// <summary>Öğrenci performansı raporu (Sınav → Öğrenci analizi).</summary>
    public static ReportDocument StudentPerformance(ReportHeaderDto header, ExamInfoDto exam, StudentAnalysisDto a)
    {
        var rows = a.Students.Select(s => new[] { s.StudentNo, s.FullName, N(s.Score) }
            .Concat(a.OutcomeCodes.Select(c => P(s.Rates.GetValueOrDefault(c))))
            .Append(s.WeakCount == 0 ? "—" : s.WeakCount.ToString()).ToArray()).ToList();
        var sections = new List<ReportSection>
        {
            new("Öğrenci bazında çıktı başarısı" + (a.Anonymized ? " (kimlik gizli)" : ""),
                [$"Çıktı başarısı: öğrencinin çıktıya bağlı sorulardan aldığı puanın (çok çıktılı soruda payı kadar) alınabilecek puana oranı. Eşik %{N(a.Threshold)}."],
                new ReportTable(["Öğrenci no", "Ad soyad", "Puan", .. a.OutcomeCodes, "Eşik altı"], rows))
        };
        sections.AddRange(a.Samples.Select(p => new ReportSection($"{p.Label} — {N(p.Score)} / {N(exam.MaxScore)}", [],
            new ReportTable(["Soru", "Cevap", "Doğru", "Puan"],
                p.Answers.Select(x => new[] { x.Number.ToString(), x.Given ?? "—", x.Correct ?? "—", $"{N(x.Score)} / {N(x.MaxPoints)}" }).ToList()))));
        sections.Add(new ReportSection("Not", ["Örnek kâğıtlar en yüksek, ortanca ve en düşük puanlı öğrenciden alınır; kimlik her zaman gizlidir."]));
        return new ReportDocument($"{exam.Name} — Öğrenci Performansı Raporu", $"{exam.CourseCode}-{exam.Name}-ogrenci-performansi", header, sections);
    }

    /// <summary>Ders öğrenme çıktısı raporu (Dönem Analizi → Öğrenme Çıktıları).</summary>
    public static ReportDocument CourseOutcomes(ReportHeaderDto header, TermReportDto r)
    {
        var c = r.Course;
        var rows = r.Outcomes.Select(o => new[] { ReportFormat.ExamType(o.ExamType), o.Code, o.Description, P(o.SuccessRate), o.Level }).ToList();
        return new ReportDocument($"{c.Code} - {c.Name} — Ders Öğrenme Çıktısı Raporu", $"{c.Code}_Ogrenme_Ciktilari", header,
        [
            new("Öğrenme Çıktıları", rows.Count == 0 ? ["Ölçülmüş öğrenme çıktısı yok."] : [],
                new ReportTable(["Sınav", "Kod", "Öğrenme Çıktısı", "Başarı", "Düzey"], rows))
        ]);
    }

    /// <summary>Dönem değerlendirme raporu: Word dönem raporuyla aynı içerik.</summary>
    public static ReportDocument Term(ReportHeaderDto header, TermReportDto r)
    {
        var c = r.Course;
        var s = r.Summary;
        var plan = c.Plan is { Count: > 0 } items ? items : [new PlanItemDto("Midterm", c.MidtermWeight), new PlanItemDto("Final", c.FinalWeight)];
        var planText = string.Join(" · ", plan.Select(p => $"{ReportFormat.ExamType(p.Type)}{(p.Count > 1 ? $" ({p.Count})" : "")} %{p.Weight}"));
        // Öğrenci tablosu ekrandaki gibi: plandaki bileşenler, bütünleme sınavı varsa bütünleme; girmediyse "G".
        var hasMid = plan.Any(p => p.Type == "Midterm");
        var hasFinal = plan.Any(p => p.Type == "Final");
        var hasMakeup = r.Exams.Any(e => e.Type == "Makeup");
        var others = plan.Where(p => p.Type is not ("Midterm" or "Final")).ToList();
        string G(decimal? v) => v is null ? "G" : N(v);
        string W(PlanItemDto p) => $"{ReportFormat.ExamType(p.Type)}{(p.Count > 1 ? $" (ort. {p.Count})" : "")} %{p.Weight}";
        var studentHeaders = new List<string> { "Öğrenci No", "Ad Soyad" };
        if (hasMid) studentHeaders.Add(W(plan.First(p => p.Type == "Midterm")));
        studentHeaders.AddRange(others.Select(W));
        if (hasFinal) studentHeaders.Add(W(plan.First(p => p.Type == "Final")));
        if (hasMakeup) studentHeaders.Add("Bütünleme");
        studentHeaders.AddRange(["Ağırlıklı", "Harf", "Durum"]);
        var studentRows = r.Students.Select(x =>
        {
            var cells = new List<string> { x.StudentNo, x.FullName };
            if (hasMid) cells.Add(G(x.Midterm));
            cells.AddRange(others.Select(p => G(x.Components?.GetValueOrDefault(p.Type))));
            if (hasFinal) cells.Add(G(x.Final));
            if (hasMakeup) cells.Add(N(x.Makeup));
            cells.AddRange([N(x.Weighted), x.Letter, (x.Passed ? "Başarılı" : "Başarısız") + (x.Note is { } note ? $" ({note})" : "")]);
            return cells.ToArray();
        }).ToList();
        var sections = new List<ReportSection>
        {
            new("Genel durum", [$"Değerlendirme planı: {planText}", $"Not kuralları sürüm {r.RulesVersion}"],
                new ReportTable(["Öğrenci", "Ağırlıklı ort.", "Medyan", "Std. sapma", "Başarılı", "Başarı oranı"],
                    [[s.StudentCount.ToString(), N(s.WeightedMean), N(s.WeightedMedian), N(s.WeightedStdDev), s.PassedCount.ToString(), P(s.SuccessRate)]])),
            new("Harf dağılımı", [], new ReportTable(r.LetterDistribution.Select(l => l.Letter).ToArray(),
                [r.LetterDistribution.Select(l => l.Count.ToString()).ToArray()])),
            new("Öğrenci notları", r.Students.Count == 0 ? ["Henüz sonuç yok."] : [], new ReportTable(studentHeaders.ToArray(), studentRows))
        };
        if (r.Outcomes.Count > 0)
            sections.Add(new ReportSection("Öğrenme Çıktıları", [], new ReportTable(["Sınav", "Kod", "Öğrenme Çıktısı", "Başarı", "Düzey"],
                r.Outcomes.Select(o => new[] { ReportFormat.ExamType(o.ExamType), o.Code, o.Description, P(o.SuccessRate), o.Level }).ToList())));
        if (r.Warnings.Count > 0)
            sections.Add(new ReportSection("Uyarılar", r.Warnings.Select(w => $"• {w}").ToList()));
        return new ReportDocument($"{c.Code} - {c.Name} — Dönem Analiz Raporu", $"{c.Code}_Donem_Raporu", header, sections);
    }

    /// <summary>İyileştirme raporu (Sınav raporu → İyileştirme önerileri ve kararlar).</summary>
    public static ReportDocument Improvements(ReportHeaderDto header, ExamInfoDto exam, IReadOnlyList<ImprovementDto> list)
    {
        var rows = list.Select(a => new[]
        {
            a.Text,
            a.Source == "Instructor" ? "Öğretim elemanı" : $"Yapay zekâ{(a.AiModel is { } m ? $" ({m})" : "")}",
            string.Join(" · ", new[]
            {
                a.OutcomeCode, a.QuestionNumbers.Count > 0 ? $"sorular {string.Join(", ", a.QuestionNumbers)}" : null, a.RateBasis,
                a.CitedRate is { } cr ? $"belirtilen {P(cr)}" : null, a.BaselineRate is { } br ? $"ölçülen {P(br)}" : null,
                a.Rationale is { Length: > 0 } why ? why : null
            }.Where(x => !string.IsNullOrEmpty(x))),
            a.Source == "Instructor" ? "—" : a.Consistent ? "Sayılarla tutarlı" : $"Sayılarla tutarsız: {a.VerificationNote}",
            a.Status switch
            {
                "Accepted" => "Kabul edildi", "Edited" => "Düzenlenerek kabul", "Rejected" => "Reddedildi", "Own" => "Öğretim elemanı değerlendirmesi",
                _ => "Karar bekliyor"
            } + (a.OriginalText is { } o ? $" (yapay zekânın önerisi: {o})" : ""),
            a.DecidedBy is null ? "—" : $"{a.DecidedBy} · {a.DecidedAt?.ToLocalTime().ToString(ReportHeaderDto.DateFormat, ReportFormat.Tr)}"
                + (a.DecisionNote is { } dn ? $" · {dn}" : "")
        }).ToList();
        return new ReportDocument($"{exam.Name} — İyileştirme Raporu", $"{exam.CourseCode}-{exam.Name}-iyilestirme", header,
        [
            new("İyileştirme önerileri ve kararlar", rows.Count == 0 ? ["Henüz öneri ya da değerlendirme yok."] :
                    [$"{list.Count(a => a.Status is "Accepted" or "Edited" or "Own")} önlem (kabul edilen, düzenlenen ya da öğretim elemanının kendi değerlendirmesi), " +
                     $"{list.Count(a => a.Status == "Proposed")} karar bekleyen öneri."],
                new ReportTable(["Öneri", "Kaynak", "Dayanak", "Doğrulama", "Karar", "Karar veren"], rows))
        ]);
    }

    /// <summary>Bölüm ya da fakülte raporu (Yönetim → Bölüm/Fakülte raporu).</summary>
    public static ReportDocument Organization(ReportHeaderDto header, OrganizationReportDto r)
    {
        var faculty = r.Scope == "Faculty";
        var done = r.Courses.Count(c => c.Completed);
        var sections = new List<ReportSection>
        {
            new("Özet", [], new ReportTable(["Ders", "Değerlendirmesi tamamlanan", "Öğrenci (ders kaydı)", "Yetersiz çıktısı olan ders"],
                [[r.Courses.Count.ToString(), $"{done} / {r.Courses.Count}", r.Courses.Sum(c => c.StudentCount).ToString(),
                  r.Courses.Count(c => c.WeakOutcomes > 0).ToString()]]))
        };
        if (faculty)
            sections.Add(new ReportSection("Bölümler", [], new ReportTable(["Bölüm", "Ders", "Tamamlanan", "Öğrenci", "Ort. başarı", "Yetersiz çıktılı ders"],
                r.Departments.Select(d => new[] { d.Name, d.CourseCount.ToString(), d.CompletedCount.ToString(), d.StudentCount.ToString(),
                    P(d.AverageSuccessRate), d.CoursesWithWeakOutcomes.ToString() }).ToList())));
        string[] headers = faculty
            ? ["Ders", "Bölüm", "Öğretim elemanı", "Sınav", "Öğrenci", "Başarı", "Yetersiz ÖÇ", "Önlem", "Durum"]
            : ["Ders", "Öğretim elemanı", "Sınav", "Öğrenci", "Başarı", "Yetersiz ÖÇ", "Önlem", "Durum"];
        sections.Add(new ReportSection("Derslerin değerlendirme durumu",
            r.Courses.Count == 0 ? ["Bu dönemde ders yok."] :
                ["Tamamlanma: sınavı var, taslakta sınav yok, plandaki her bileşenin sınavı ve sonucu var, çıktı başarısı ölçülmüş ve en az bir değerlendirme/önlem yazılmış."],
            new ReportTable(headers, r.Courses.Select(c => (faculty
                    ? new[] { $"{c.Code} {c.Name}", c.Department, c.Instructors }
                    : new[] { $"{c.Code} {c.Name}", c.Instructors })
                .Concat([
                    $"{c.ExamCount}{(c.DraftCount > 0 ? $" ({c.DraftCount} taslak)" : "")}", c.StudentCount.ToString(),
                    P(c.StudentCount > 0 ? c.SuccessRate : null), c.WeakOutcomes.ToString(), c.Measures.ToString(),
                    c.Completed ? "Tamamlandı" : $"Eksik: {string.Join(" · ", c.Missing)}"
                ]).ToArray()).ToList())));
        var stem = (faculty ? "Fakulte_Raporu_" : "Bolum_Raporu_") + r.TermLabel.Replace(' ', '_');
        return new ReportDocument(r.Title, stem, header, sections);
    }
}

/// <summary>İndirilen dosya: biçim adı (pdf, excel, word) → içerik, içerik türü ve dosya adı.</summary>
public static class ReportFile
{
    public static (byte[] Bytes, string ContentType, string FileName) Render(IReportDocumentRenderer renderer, ReportDocument doc, string? format)
    {
        var stem = string.Join("_", doc.FileStem.Split(Path.GetInvalidFileNameChars()));
        return (format ?? "").ToLowerInvariant() switch
        {
            "pdf" => (renderer.Pdf(doc), "application/pdf", stem + ".pdf"),
            "excel" or "xlsx" => (renderer.Excel(doc), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", stem + ".xlsx"),
            "word" or "docx" => (renderer.Word(doc), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", stem + ".docx"),
            _ => throw new BadRequestException("Biçim pdf, excel ya da word olmalı.", "format")
        };
    }
}
