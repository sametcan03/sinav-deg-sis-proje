using Microsoft.AspNetCore.Mvc;
using Sds.Application.Outcomes;
using Sds.Core.Enums;

namespace Sds.Api.Controllers;

/// <summary>Derse ait öğrenme çıktıları. Okuma: dersi görebilen herkes. Değişiklik: Admin ya da derse atanmış öğretim üyesi.</summary>
[ApiController]
[Route("api/courses/{courseId:guid}/outcomes")]
public class OutcomesController(OutcomeService outcomes) : ControllerBase
{
    private const long MaxImportBytes = 10 * 1024 * 1024;

    [HttpGet]
    public async Task<ActionResult<List<LearningOutcomeDto>>> List(Guid courseId, CancellationToken ct) =>
        await outcomes.ListAsync(courseId, ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid courseId, LearningOutcomeRequest request, CancellationToken ct)
    {
        var created = await outcomes.CreateAsync(courseId, request, ct);
        return Created($"/api/courses/{courseId}/outcomes/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<LearningOutcomeDto>> Update(
        Guid courseId, Guid id, LearningOutcomeRequest request, CancellationToken ct) =>
        await outcomes.UpdateAsync(courseId, id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid courseId, Guid id, CancellationToken ct)
    {
        await outcomes.DeleteAsync(courseId, id, ct);
        return NoContent();
    }

    /// <summary>Düz metinden toplu içe aktarma (satır başına bir kazanım).</summary>
    [HttpPost("import")]
    public async Task<ActionResult<OutcomeImportResultDto>> Import(
        Guid courseId, OutcomeImportRequest request, CancellationToken ct) =>
        await outcomes.ImportAsync(courseId, request, ct);

    /// <summary>PDF, DOCX ya da TXT dosyasından toplu içe aktarma (multipart, alan adı "file").</summary>
    [HttpPost("import-file")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxImportBytes + 64 * 1024)]
    public async Task<ActionResult<OutcomeImportResultDto>> ImportFile(
        Guid courseId, IFormFile file, [FromForm] bool replace, [FromForm] OutcomeSource source, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return await outcomes.ImportFileAsync(courseId, file.FileName, buffer.ToArray(), replace,
            source == 0 ? OutcomeSource.Manual : source, ct);
    }
}
