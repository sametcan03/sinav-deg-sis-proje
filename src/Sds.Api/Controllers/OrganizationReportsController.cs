using Microsoft.AspNetCore.Mvc;
using Sds.Application.Recovery;
using Sds.Application.Reports;

namespace Sds.Api.Controllers;

/// <summary>7.2 Bölüm ve fakülte raporları, tamamlanma takibi; 7.5 geri dönüşüm (silinenleri geri yükleme).</summary>
[ApiController]
[Route("api")]
public class OrganizationReportsController(OrganizationReportService org, RecoveryService recovery) : ControllerBase
{
    /// <summary>Bölüm raporu: Bölüm Başkanlığı kendi bölümü, Dekanlık fakültesindeki bölümler.</summary>
    [HttpGet("reports/department")]
    public async Task<ActionResult<OrganizationReportDto>> Department(Guid? departmentId, Guid? termId, CancellationToken ct) =>
        await org.DepartmentAsync(departmentId, termId, ct);

    /// <summary>Fakülte raporu: Dekanlık Yönetimi.</summary>
    [HttpGet("reports/faculty")]
    public async Task<ActionResult<OrganizationReportDto>> Faculty(Guid? termId, CancellationToken ct) =>
        await org.FacultyAsync(termId, ct);

    /// <summary>6.2 Bölüm raporu dosyası: format pdf, excel ya da word.</summary>
    [HttpGet("reports/department/file")]
    public async Task<IActionResult> DepartmentFile(Guid? departmentId, Guid? termId, [FromQuery] string format,
        [FromServices] IReportDocumentRenderer documents, CancellationToken ct) =>
        DocumentFile(documents, await org.DepartmentAsync(departmentId, termId, ct), format);

    /// <summary>6.2 Fakülte raporu dosyası: format pdf, excel ya da word.</summary>
    [HttpGet("reports/faculty/file")]
    public async Task<IActionResult> FacultyFile(Guid? termId, [FromQuery] string format, [FromServices] IReportDocumentRenderer documents,
        CancellationToken ct) => DocumentFile(documents, await org.FacultyAsync(termId, ct), format);

    private FileContentResult DocumentFile(IReportDocumentRenderer documents, OrganizationReportDto report, string format)
    {
        var (bytes, type, name) = ReportFile.Render(documents, ReportDocuments.Organization(ReportHeaderService.Organization(report), report), format);
        return File(bytes, type, name);
    }

    [HttpGet("recovery/deleted")]
    public async Task<ActionResult<List<DeletedItemDto>>> Deleted(CancellationToken ct) => await recovery.DeletedAsync(ct);

    [HttpPost("recovery/courses/{id:guid}/restore")]
    public async Task<IActionResult> RestoreCourse(Guid id, CancellationToken ct)
    {
        await recovery.RestoreCourseAsync(id, ct);
        return NoContent();
    }

    [HttpPost("recovery/exams/{id:guid}/restore")]
    public async Task<IActionResult> RestoreExam(Guid id, CancellationToken ct)
    {
        await recovery.RestoreExamAsync(id, ct);
        return NoContent();
    }

    /// <summary>Bir puan değişikliğini geri alır (7.5 işlem geri alma).</summary>
    [HttpPost("exams/{examId:guid}/score-changes/{changeId:guid}/undo")]
    public async Task<IActionResult> UndoScoreChange(Guid examId, Guid changeId, CancellationToken ct)
    {
        await recovery.UndoScoreChangeAsync(examId, changeId, ct);
        return NoContent();
    }
}
