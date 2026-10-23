using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Organization;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/departments")]
public class DepartmentsController(DepartmentService departments) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DepartmentDto>>> List([FromQuery] Guid? facultyId, CancellationToken ct) =>
        await departments.ListAsync(facultyId, ct);

    [HttpPost]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Create(DepartmentRequest request, CancellationToken ct)
    {
        var created = await departments.CreateAsync(request, ct);
        return Created($"/api/departments/{created.Id}", created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<ActionResult<DepartmentDto>> Update(Guid id, DepartmentRequest request, CancellationToken ct) =>
        await departments.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.AdminOnly)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await departments.DeleteAsync(id, ct);
        return NoContent();
    }
}
