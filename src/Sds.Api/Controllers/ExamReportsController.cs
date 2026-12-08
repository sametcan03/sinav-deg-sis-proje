using Sds.Application.Audit;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>Sınav analiz raporu. Okuma: sınavı görebilen herkes. Yapay zeka yorumu üretme: derse atanmış öğretim elemanı.</summary>
[ApiController]
[Route("api/exams/{examId:guid}/report")]
public class ExamReportsController(
    ReportService reports, IReportPdfRenderer pdf, IExcelExporter excel, IConfiguration config,
    Sds.Application.Improvements.ImprovementService improvements, ReportHeaderService headers, IReportDocumentRenderer documents) : ControllerBase
{
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet]
    public async Task<ActionResult<ExamReportDto>> Get(Guid examId, CancellationToken ct) =>
        await reports.BuildAsync(examId, ct);

    /// <summary>Öğrenci bazında çıktı başarısı ve yüksek/orta/düşük örnek kâğıtlar (5.2, 5.3). anonymize=true: kimlik gizli.</summary>
    [HttpGet("students")]
    public async Task<ActionResult<StudentAnalysisDto>> Students(Guid examId, bool anonymize, CancellationToken ct) =>
        await reports.BuildStudentAnalysisAsync(examId, anonymize, ct);

    /// <summary>İyileştirme önerileri ve öğretim elemanının değerlendirmeleri (6.1); her öneri doğrulama sonucuyla.</summary>
    [HttpGet("improvements")]
    public async Task<ActionResult<List<Sds.Application.Improvements.ImprovementDto>>> Improvements(Guid examId, CancellationToken ct) =>
        await improvements.ListAsync(examId, ct);

    /// <summary>Öneriye karar: Accept, Edit (yeni metinle) ya da Reject.</summary>
    [HttpPost("improvements/{id:guid}/decision")]
    public async Task<ActionResult<Sds.Application.Improvements.ImprovementDto>> Decide(Guid examId, Guid id,
        Sds.Application.Improvements.ImprovementDecisionRequest request, CancellationToken ct) =>
        await improvements.DecideAsync(examId, id, request, ct);

    /// <summary>Öğretim elemanının kendi değerlendirmesi / önlemi.</summary>
    [HttpPost("improvements")]
    public async Task<ActionResult<Sds.Application.Improvements.ImprovementDto>> AddOwn(Guid examId,
        Sds.Application.Improvements.OwnEvaluationRequest request, CancellationToken ct) =>
        await improvements.AddOwnAsync(examId, request, ct);

    /// <summary>Word raporu (7.1).</summary>
    [HttpGet("word")]
    public async Task<IActionResult> GetWord(Guid examId, [FromServices] IWordReportRenderer word, CancellationToken ct)
    {
        var report = await reports.BuildAsync(examId, ct);
        return File(word.ExamReport(report, await improvements.ListAsync(examId, ct), await headers.ExamAsync(examId, ct)), "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            FormHeader.FileName($"{report.Exam.CourseCode}-{report.Exam.Name}-rapor.docx"));
    }

    /// <summary>Bu sınavdaki soruların önceki kullanımları ve başarıları (7.4).</summary>
    [HttpGet("question-history")]
    public async Task<ActionResult<Dictionary<int, List<QuestionUsageDto>>>> QuestionHistory(Guid examId,
        [FromServices] QuestionBankService bank, CancellationToken ct)
    {
        await reports.BuildAsync(examId, ct); // görünürlük denetimi
        return await bank.HistoryForExamAsync(examId, ct);
    }

    /// <summary>Grafikli PDF rapor.</summary>
    [HttpGet("pdf")]
    public async Task<IActionResult> GetPdf(Guid examId, CancellationToken ct)
    {
        var report = await reports.BuildAsync(examId, ct);
        var fileName = $"{report.Exam.CourseCode}-{report.Exam.Name}-rapor.pdf";
        return File(pdf.Render(report, await headers.ExamAsync(examId, ct)), "application/pdf", string.Join("_", fileName.Split(Path.GetInvalidFileNameChars())));
    }

    /// <summary>Sınav Başarısı Analiz ve Değerlendirme Formu (Excel).</summary>
    [HttpGet("excel")]
    /// <param name="identified">5.3 true: "Liste" sayfası öğrenci kimlikli (denetim kaydına geçer); varsayılan kimliksiz.</param>
    public async Task<IActionResult> GetExcel(Guid examId, [FromServices] ExportAudit audit, [FromQuery] bool identified, CancellationToken ct)
    {
        var report = await reports.BuildAsync(examId, ct);
        var sheet = await reports.BuildScoreSheetAsync(examId, !identified, ct);
        if (identified)
            await audit.IdentifiedAsync("Exam", examId, "sınav analiz formu (Excel)", ct);
        var bytes = excel.ExamAnalysis(FormHeader.From(config) with { Report = await headers.ExamAsync(examId, ct) }, report, sheet);
        return File(bytes, ExcelType, FormHeader.FileName($"{report.Exam.CourseCode}-{report.Exam.Name}-analiz.xlsx"));
    }

    /// <summary>6.2 Öğrenci performansı raporu: format pdf, excel ya da word. identified=true kimlikli (kayda geçer).</summary>
    [HttpGet("students/file")]
    public async Task<IActionResult> StudentsFile(Guid examId, [FromQuery] string format, [FromQuery] bool identified,
        [FromServices] ExportAudit audit, CancellationToken ct)
    {
        var report = await reports.BuildAsync(examId, ct);
        var analysis = await reports.BuildStudentAnalysisAsync(examId, !identified, ct);
        // Biçim geçersizse dosya üretilmez ve kayıt yazılmaz.
        var file = DocumentFile(ReportDocuments.StudentPerformance(await headers.ExamAsync(examId, ct), report.Exam, analysis), format);
        if (identified)
            await audit.IdentifiedAsync("Exam", examId, $"öğrenci performansı raporu ({format})", ct);
        return file;
    }

    /// <summary>6.2 İyileştirme raporu: format pdf, excel ya da word.</summary>
    [HttpGet("improvements/file")]
    public async Task<IActionResult> ImprovementsFile(Guid examId, [FromQuery] string format, CancellationToken ct)
    {
        var report = await reports.BuildAsync(examId, ct);
        return DocumentFile(ReportDocuments.Improvements(await headers.ExamAsync(examId, ct), report.Exam, await improvements.ListAsync(examId, ct)), format);
    }

    private FileContentResult DocumentFile(ReportDocument doc, string format)
    {
        var (bytes, type, name) = ReportFile.Render(documents, doc, format);
        return File(bytes, type, name);
    }

    /// <summary>5.3 Bir öğrencinin çıktı başarısı (sonuç ayrıntısı için).</summary>
    [HttpGet("students/{resultId:guid}/outcomes")]
    public async Task<ActionResult<List<StudentOutcomeDto>>> StudentOutcomes(Guid examId, Guid resultId, CancellationToken ct) =>
        await reports.StudentOutcomesAsync(examId, resultId, ct);

    /// <summary>İstatistiklerden yapay zeka yorumu üretir ve saklar; güncel raporu döner.</summary>
    [HttpPost("analysis")]
    public async Task<ActionResult<ExamReportDto>> GenerateAnalysis(Guid examId, CancellationToken ct) =>
        await reports.GenerateAnalysisAsync(examId, ct);
}
