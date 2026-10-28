using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>Sınav analiz raporu. Okuma: sınavı görebilen herkes. Yapay zeka yorumu üretme: Admin ya da derse atanmış öğretim üyesi.</summary>
[ApiController]
[Route("api/exams/{examId:guid}/report")]
public class ExamReportsController(ReportService reports, IReportPdfRenderer pdf) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ExamReportDto>> Get(Guid examId, CancellationToken ct) =>
        await reports.BuildAsync(examId, ct);

    /// <summary>Grafikli PDF rapor.</summary>
    [HttpGet("pdf")]
    public async Task<IActionResult> GetPdf(Guid examId, CancellationToken ct)
    {
        var report = await reports.BuildAsync(examId, ct);
        var fileName = $"{report.Exam.CourseCode}-{report.Exam.Name}-rapor.pdf";
        return File(pdf.Render(report), "application/pdf", string.Join("_", fileName.Split(Path.GetInvalidFileNameChars())));
    }

    /// <summary>İstatistiklerden yapay zeka yorumu üretir ve saklar; güncel raporu döner.</summary>
    [HttpPost("analysis")]
    public async Task<ActionResult<ExamReportDto>> GenerateAnalysis(Guid examId, CancellationToken ct) =>
        await reports.GenerateAnalysisAsync(examId, ct);
}
