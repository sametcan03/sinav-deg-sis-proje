using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Courses;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>Dönem değerlendirmesi (vize + final/bütünleme) ve ağırlıklar. Okuma: dersi görebilen herkes.</summary>
[ApiController]
[Route("api/courses/{courseId:guid}")]
public class CourseTermController(TermReportService terms, CourseService courses, IExcelExporter excel, IConfiguration config,
    TermComparisonService comparison)
    : ControllerBase
{
    /// <summary>Önceki dönemlerle karşılaştırma (5.4): aynı bölümde aynı kodlu dersin dönemleri.</summary>
    [HttpGet("term-comparison")]
    public async Task<ActionResult<TermComparisonDto>> Compare(Guid courseId, CancellationToken ct) =>
        await comparison.CompareAsync(courseId, ct);

    /// <summary>Dönem raporu Word (7.1).</summary>
    [HttpGet("term-report/word")]
    public async Task<IActionResult> GetWord(Guid courseId, [FromServices] IWordReportRenderer word, CancellationToken ct)
    {
        var report = await terms.BuildAsync(courseId, ct);
        return File(word.TermReport(report), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", FormHeader.FileName($"{report.Course.Code}_Donem_Raporu.docx"));
    }

    /// <summary>Soru bankası (7.4): aynı kodlu dersin bütün dönemlerindeki sorular ve geçmiş başarıları.</summary>
    [HttpGet("question-bank")]
    public async Task<ActionResult<QuestionBankDto>> Bank(Guid courseId, [FromServices] QuestionBankService bank, CancellationToken ct) =>
        await bank.BankAsync(courseId, ct);

    [HttpGet("term-report")]
    public async Task<ActionResult<TermReportDto>> Get(Guid courseId, CancellationToken ct) =>
        await terms.BuildAsync(courseId, ct);

    [HttpGet("term-report/excel")]
    public async Task<IActionResult> GetExcel(Guid courseId, CancellationToken ct)
    {
        var report = await terms.BuildAsync(courseId, ct);
        return File(excel.TermAnalysis(FormHeader.From(config), report),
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
