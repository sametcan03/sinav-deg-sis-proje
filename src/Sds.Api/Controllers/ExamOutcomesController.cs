using Microsoft.AspNetCore.Mvc;
using Sds.Application.Mapping;

namespace Sds.Api.Controllers;

/// <summary>
/// Sınav kağıdı ve soru – öğrenme çıktısı eşleştirmesi. Okuma: sınavı görebilen herkes.
/// Değişiklik: derse atanmış öğretim elemanı.
/// </summary>
[ApiController]
[Route("api/exams/{examId:guid}")]
public class ExamOutcomesController(ExamPaperService papers, OutcomeMappingService mapping) : ControllerBase
{
    // ---------- Sınav kağıdı ----------

    [HttpGet("paper")]
    public async Task<ActionResult<ExamPaperDto>> GetPaper(Guid examId, CancellationToken ct) =>
        await papers.GetAsync(examId, ct);

    /// <summary>PDF, DOCX ya da TXT sınav kağıdı yükler (multipart, alan adı "file").</summary>
    [HttpPost("paper")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ExamPaperService.MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<ExamPaperDto>> UploadPaper(Guid examId, IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return await papers.UploadAsync(examId, file.FileName, buffer.ToArray(), ct);
    }

    /// <summary>Sınav kağıdını düz metin olarak kaydeder.</summary>
    [HttpPut("paper/text")]
    public async Task<ActionResult<ExamPaperDto>> SetPaperText(Guid examId, ExamPaperTextRequest request, CancellationToken ct) =>
        await papers.SetTextAsync(examId, request, ct);

    [HttpDelete("paper")]
    public async Task<IActionResult> DeletePaper(Guid examId, CancellationToken ct)
    {
        await papers.DeleteAsync(examId, ct);
        return NoContent();
    }

    // ---------- Eşleştirme ----------

    [HttpGet("outcome-mapping")]
    public async Task<ActionResult<ExamMappingDto>> GetMapping(Guid examId, CancellationToken ct) =>
        await mapping.GetAsync(examId, ct);

    /// <summary>Yapay zekadan soru – kazanım önerisi alır (öneriler onay bekler).</summary>
    [HttpPost("outcome-mapping/suggest")]
    public async Task<ActionResult<ExamMappingDto>> Suggest(Guid examId, SuggestMappingRequest? request, CancellationToken ct) =>
        await mapping.SuggestAsync(examId, request ?? new SuggestMappingRequest(), ct);

    [HttpPost("outcome-mapping/approve-all")]
    public async Task<ActionResult<ExamMappingDto>> ApproveAll(Guid examId, CancellationToken ct) =>
        await mapping.ApproveAllAsync(examId, ct);

    /// <summary>Tek bir öneriyi kabul eder (accept=true) ya da siler (accept=false).</summary>
    [HttpPost("questions/{number:int}/outcomes/{outcomeId:guid}/decision")]
    public async Task<ActionResult<ExamMappingDto>> DecideSuggestion(
        Guid examId, int number, Guid outcomeId, [FromQuery] bool accept, CancellationToken ct) =>
        await mapping.DecideSuggestionAsync(examId, number, outcomeId, accept, ct);

    [HttpPut("questions/{number:int}/outcomes")]
    public async Task<ActionResult<ExamMappingDto>> SetQuestionOutcomes(
        Guid examId, int number, QuestionOutcomesRequest request, CancellationToken ct) =>
        await mapping.SetQuestionOutcomesAsync(examId, number, request, ct);
}
