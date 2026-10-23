using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Organization;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/faculties")]
public class FacultiesController(FacultyService faculties) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<FacultyDto>>> List(CancellationToken ct) =>
        await faculties.ListAsync(ct);

    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Create(FacultyRequest request, CancellationToken ct)
    {
        var created = await faculties.CreateAsync(request, ct);
        return Created($"/api/faculties/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<FacultyDto>> Update(Guid id, FacultyRequest request, CancellationToken ct) =>
        await faculties.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await faculties.DeleteAsync(id, ct);
        return NoContent();
    }
}
