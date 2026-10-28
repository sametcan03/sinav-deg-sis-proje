using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Exams;

namespace Sds.Api.Controllers;

/// <summary>
/// Sınavlar. Okuma: dersi görebilen herkes. Değişiklik: Admin ya da derse atanmış öğretim üyesi
/// (servis katmanında kontrol edilir). Kilit açma ve arşivleme yalnızca Admin.
/// </summary>
[ApiController]
[Route("api/exams")]
public class ExamsController(ExamService exams) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ExamDto>>> List([FromQuery] Guid? courseId, CancellationToken ct) =>
        await exams.ListAsync(courseId, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ExamDto>> Get(Guid id, CancellationToken ct) =>
        await exams.GetAsync(id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(CreateExamRequest request, CancellationToken ct)
    {
        var created = await exams.CreateAsync(request, ct);
        return Created($"/api/exams/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ExamDto>> Update(Guid id, ExamRequest request, CancellationToken ct) =>
        await exams.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await exams.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/questions")]
    public async Task<ActionResult<ExamDto>> SetQuestions(Guid id, ExamQuestionsRequest request, CancellationToken ct) =>
        await exams.SetQuestionsAsync(id, request, ct);

    [HttpPost("{id:guid}/complete")]
    public async Task<ActionResult<ExamDto>> Complete(Guid id, CancellationToken ct) =>
        await exams.CompleteAsync(id, ct);

    [HttpPost("{id:guid}/reopen")]
    public async Task<ActionResult<ExamDto>> Reopen(Guid id, CancellationToken ct) =>
        await exams.ReopenAsync(id, ct);

    [HttpPost("{id:guid}/lock")]
    public async Task<ActionResult<ExamDto>> Lock(Guid id, CancellationToken ct) =>
        await exams.LockAsync(id, ct);

    [HttpPost("{id:guid}/unlock")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<ExamDto>> Unlock(Guid id, CancellationToken ct) =>
        await exams.UnlockAsync(id, ct);

    [HttpPost("{id:guid}/archive")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<ExamDto>> Archive(Guid id, ArchiveExamRequest request, CancellationToken ct) =>
        await exams.ArchiveAsync(id, request, ct);
}
