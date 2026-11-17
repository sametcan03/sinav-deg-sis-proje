using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Organization;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/faculties")]
// Fakülteler kurulumda oluşur (yönergede fakülte tanımlayan rol yok); Dekanlık kendi fakültesinin adını düzenler.
public class FacultiesController(FacultyService faculties) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<FacultyDto>>> List(CancellationToken ct) =>
        await faculties.ListAsync(ct);

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.Dean)]
    public async Task<ActionResult<FacultyDto>> Update(Guid id, FacultyRequest request, CancellationToken ct) =>
        await faculties.UpdateAsync(id, request, ct);
}
