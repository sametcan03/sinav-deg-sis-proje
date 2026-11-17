using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Terms;

namespace Sds.Api.Controllers;

/// <summary>Akademik dönemler. Listeyi herkes görür; açma, kapatma, yeniden açma ve arşivleme Dekanlıktadır.</summary>
[ApiController]
[Route("api/terms")]
public class AcademicTermsController(AcademicTermService terms) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AcademicTermDto>>> List(CancellationToken ct) =>
        await terms.ListAsync(ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AcademicTermDto>> Get(Guid id, CancellationToken ct) =>
        await terms.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Policies.CanManageTerms)]
    public async Task<IActionResult> Create(AcademicTermRequest request, CancellationToken ct)
    {
        var created = await terms.CreateAsync(request, ct);
        return Created($"/api/terms/{created.Id}", created);
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Policy = Policies.CanManageTerms)]
    public async Task<ActionResult<AcademicTermDto>> Close(Guid id, CancellationToken ct) =>
        await terms.CloseAsync(id, ct);

    [HttpPost("{id:guid}/reopen")]
    [Authorize(Policy = Policies.CanManageTerms)]
    public async Task<ActionResult<AcademicTermDto>> Reopen(Guid id, CancellationToken ct) =>
        await terms.ReopenAsync(id, ct);

    [HttpPost("{id:guid}/archive")]
    [Authorize(Policy = Policies.CanManageTerms)]
    public async Task<ActionResult<AcademicTermDto>> Archive(Guid id, CancellationToken ct) =>
        await terms.ArchiveAsync(id, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.CanManageTerms)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await terms.DeleteAsync(id, ct);
        return NoContent();
    }
}
