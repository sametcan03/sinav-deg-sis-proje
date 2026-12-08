using Microsoft.AspNetCore.Mvc;
using Sds.Application.Courses;

namespace Sds.Api.Controllers;

/// <summary>
/// Devamsızlık / imza eksikliği nedeniyle dersten kalma işaretleri. Devamsızlık sistemi bağlandığında toplu aktarım
/// (<c>POST .../attendance-failures/import</c>) bu listeyi doldurur. Yazma: dersin sorumlu öğretim elemanı.
/// </summary>
[ApiController]
[Route("api/courses/{courseId:guid}/attendance-failures")]
public class CourseFailuresController(CourseFailureService failures) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CourseFailureDto>>> List(Guid courseId, CancellationToken ct) =>
        await failures.ListAsync(courseId, ct);

    [HttpPost]
    public async Task<ActionResult<CourseFailureDto>> Mark(Guid courseId, CourseFailureRequest request, CancellationToken ct) =>
        await failures.MarkAsync(courseId, request, ct);

    [HttpPost("import")]
    public async Task<ActionResult<CourseFailureImportResultDto>> Import(Guid courseId, CourseFailureImportRequest request, CancellationToken ct) =>
        await failures.ImportAsync(courseId, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Remove(Guid courseId, Guid id, CancellationToken ct)
    {
        await failures.RemoveAsync(courseId, id, ct);
        return NoContent();
    }
}
