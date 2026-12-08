using Sds.Application.Audit;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Courses;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>Dönem değerlendirmesi (vize + final/bütünleme) ve ağırlıklar. Okuma: dersi görebilen herkes.</summary>
[ApiController]
[Route("api/courses/{courseId:guid}")]
public class CourseTermController(TermReportService terms, CourseService courses, IExcelExporter excel, IConfiguration config,
    TermComparisonService comparison, ReportHeaderService headers, IReportDocumentRenderer documents)
    : ControllerBase
{
    /// <summary>Önceki dönemlerle karşılaştırma (5.4): aynı bölümde aynı kodlu dersin dönemleri.</summary>
    [HttpGet("term-comparison")]
    public async Task<ActionResult<TermComparisonDto>> Compare(Guid courseId, [FromQuery] Guid? termId, CancellationToken ct) =>
        await comparison.CompareAsync(courseId, ct, termId);

    private async Task<TermReportDto> ForDownloadAsync(Guid courseId, bool identified, ExportAudit audit, string what, CancellationToken ct)
    {
        var report = await terms.BuildAsync(courseId, ct);
        if (!identified)
            return TermReportService.Anonymize(report);
        await audit.IdentifiedAsync("Course", courseId, what, ct);
        return report;
    }

    /// <summary>Dönem raporu Word (7.1).</summary>
    [HttpGet("term-report/word")]
    /// <param name="identified">5.3 true: öğrenci kimlikli (denetim kaydına geçer); varsayılan kimliksiz.</param>
    public async Task<IActionResult> GetWord(Guid courseId, [FromServices] IWordReportRenderer word, [FromServices] ExportAudit audit,
        [FromQuery] bool identified, CancellationToken ct)
    {
        var report = await ForDownloadAsync(courseId, identified, audit, "dönem raporu (Word)", ct);
        return File(word.TermReport(report, await headers.CourseAsync(courseId, null, ct)), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", FormHeader.FileName($"{report.Course.Code}_Donem_Raporu.docx"));
    }

    /// <summary>6.2 Dönem raporu PDF.</summary>
    /// <param name="identified">5.3 true: öğrenci kimlikli (denetim kaydına geçer); varsayılan kimliksiz.</param>
    [HttpGet("term-report/pdf")]
    public async Task<IActionResult> GetPdf(Guid courseId, [FromServices] ExportAudit audit, [FromQuery] bool identified, CancellationToken ct)
    {
        var report = await ForDownloadAsync(courseId, identified, audit, "dönem raporu (PDF)", ct);
        return DocumentFile(ReportDocuments.Term(await headers.CourseAsync(courseId, null, ct), report), "pdf");
    }

    /// <summary>6.2 Ders öğrenme çıktısı raporu: format pdf, excel ya da word.</summary>
    [HttpGet("outcomes-report")]
    public async Task<IActionResult> OutcomesReport(Guid courseId, [FromQuery] string format, CancellationToken ct)
    {
        var report = await terms.BuildAsync(courseId, ct);
        return DocumentFile(ReportDocuments.CourseOutcomes(await headers.CourseAsync(courseId, null, ct), report), format);
    }

    private FileContentResult DocumentFile(ReportDocument doc, string format)
    {
        var (bytes, type, name) = ReportFile.Render(documents, doc, format);
        return File(bytes, type, name);
    }

    /// <summary>Soru bankası (7.4): aynı kodlu dersin bütün dönemlerindeki sorular ve geçmiş başarıları.</summary>
    [HttpGet("question-bank")]
    public async Task<ActionResult<QuestionBankDto>> Bank(Guid courseId, [FromServices] QuestionBankService bank, CancellationToken ct) =>
        await bank.BankAsync(courseId, ct);

    [HttpGet("term-report")]
    public async Task<ActionResult<TermReportDto>> Get(Guid courseId, CancellationToken ct) =>
        await terms.BuildAsync(courseId, ct);

    [HttpGet("term-report/excel")]
    /// <param name="identified">5.3 true: öğrenci kimlikli (denetim kaydına geçer); varsayılan kimliksiz.</param>
    public async Task<IActionResult> GetExcel(Guid courseId, [FromServices] ExportAudit audit, [FromQuery] bool identified, CancellationToken ct)
    {
        var report = await ForDownloadAsync(courseId, identified, audit, "dönem analizi (Excel)", ct);
        return File(excel.TermAnalysis(FormHeader.From(config) with { Report = await headers.CourseAsync(courseId, null, ct) }, report),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            FormHeader.FileName($"{report.Course.Code}-donem-analizi.xlsx"));
    }

    /// <summary>Vize ağırlığı (derse atanmış öğretim elemanı).</summary>
    [HttpPut("weights")]
    public async Task<ActionResult<CourseDto>> SetWeights(Guid courseId, CourseWeightRequest request, CancellationToken ct) =>
        await courses.SetMidtermWeightAsync(courseId, request, ct);

    /// <summary>Değerlendirme planı: bileşenler ve yüzde ağırlıkları (toplam 100). Sorumlu öğretim elemanı, açık dönemde.</summary>
    [HttpPut("plan")]
    public async Task<ActionResult<CourseDto>> SetPlan(Guid courseId, AssessmentPlanRequest request, CancellationToken ct) =>
        await courses.SetAssessmentPlanAsync(courseId, request, ct);
}
