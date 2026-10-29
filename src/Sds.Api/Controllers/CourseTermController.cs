using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Courses;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>Dönem değerlendirmesi (vize + final/bütünleme) ve ağırlıklar. Okuma: dersi görebilen herkes.</summary>
[ApiController]
[Route("api/courses/{courseId:guid}")]
public class CourseTermController(TermReportService terms, CourseService courses, IExcelExporter excel, IConfiguration config)
    : ControllerBase
{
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

    /// <summary>Vize ağırlığı (Admin ya da derse atanmış öğretim üyesi).</summary>
    [HttpPut("weights")]
    public async Task<ActionResult<CourseDto>> SetWeights(Guid courseId, CourseWeightRequest request, CancellationToken ct) =>
        await courses.SetMidtermWeightAsync(courseId, request, ct);
}
