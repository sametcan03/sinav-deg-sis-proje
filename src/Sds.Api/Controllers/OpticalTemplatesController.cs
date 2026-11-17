using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.OpticalTemplates;

namespace Sds.Api.Controllers;

/// <summary>Optik okuyucu şablonları. Okuma ve önizleme: giriş yapmış herkes (yalnızca aktifler). Yönetim: Dekanlık Yönetimi.</summary>
[ApiController]
[Route("api/optical-templates")]
public class OpticalTemplatesController(OpticalTemplateService templates) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<OpticalTemplateDto>>> List(CancellationToken ct) =>
        await templates.ListAsync(ct);

    /// <summary>Şablonun bütün sürümleri (3.5).</summary>
    [HttpGet("{id:guid}/versions")]
    public async Task<ActionResult<List<Sds.Application.Common.VersionDto>>> Versions(Guid id, CancellationToken ct) =>
        await templates.VersionsAsync(id, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OpticalTemplateDto>> Get(Guid id, CancellationToken ct) =>
        await templates.GetAsync(id, ct);

    [HttpPost("{id:guid}/preview")]
    public async Task<ActionResult<List<OpticalPreviewRowDto>>> Preview(
        Guid id, OpticalPreviewRequest request, CancellationToken ct) =>
        await templates.PreviewAsync(id, request, ct);

    [HttpPost]
    [Authorize(Policy = Policies.Dean)]
    public async Task<IActionResult> Create(OpticalTemplateRequest request, CancellationToken ct)
    {
        var created = await templates.CreateAsync(request, ct);
        return Created($"/api/optical-templates/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Dean)]
    public async Task<ActionResult<OpticalTemplateDto>> Update(
        Guid id, OpticalTemplateRequest request, CancellationToken ct) =>
        await templates.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.Dean)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await templates.DeleteAsync(id, ct);
        return NoContent();
    }
}
