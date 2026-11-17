using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>Sınav analiz raporu. Okuma: sınavı görebilen herkes. Yapay zeka yorumu üretme: derse atanmış öğretim elemanı.</summary>
[ApiController]
[Route("api/exams/{examId:guid}/report")]
public class ExamReportsController(
    ReportService reports, IReportPdfRenderer pdf, IExcelExporter excel, IConfiguration config) : ControllerBase
{
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet]
    public async Task<ActionResult<ExamReportDto>> Get(Guid examId, CancellationToken ct) =>
        await reports.BuildAsync(examId, ct);

    /// <summary>Öğrenci bazında çıktı başarısı ve yüksek/orta/düşük örnek kâğıtlar (5.2, 5.3). anonymize=true: kimlik gizli.</summary>
    [HttpGet("students")]
    public async Task<ActionResult<StudentAnalysisDto>> Students(Guid examId, bool anonymize, CancellationToken ct) =>
        await reports.BuildStudentAnalysisAsync(examId, anonymize, ct);

    /// <summary>Grafikli PDF rapor.</summary>
    [HttpGet("pdf")]
    public async Task<IActionResult> GetPdf(Guid examId, CancellationToken ct)
    {
        var report = await reports.BuildAsync(examId, ct);
        var fileName = $"{report.Exam.CourseCode}-{report.Exam.Name}-rapor.pdf";
        return File(pdf.Render(report), "application/pdf", string.Join("_", fileName.Split(Path.GetInvalidFileNameChars())));
    }

    /// <summary>Sınav Başarısı Analiz ve Değerlendirme Formu (Excel).</summary>
    [HttpGet("excel")]
    public async Task<IActionResult> GetExcel(Guid examId, CancellationToken ct)
    {
        var report = await reports.BuildAsync(examId, ct);
        var sheet = await reports.BuildScoreSheetAsync(examId, ct);
        var bytes = excel.ExamAnalysis(FormHeader.From(config), report, sheet);
        return File(bytes, ExcelType, FormHeader.FileName($"{report.Exam.CourseCode}-{report.Exam.Name}-analiz.xlsx"));
    }

    /// <summary>İstatistiklerden yapay zeka yorumu üretir ve saklar; güncel raporu döner.</summary>
    [HttpPost("analysis")]
    public async Task<ActionResult<ExamReportDto>> GenerateAnalysis(Guid examId, CancellationToken ct) =>
        await reports.GenerateAnalysisAsync(examId, ct);
}
