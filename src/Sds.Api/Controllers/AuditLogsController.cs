using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Audit;
using Sds.Application.Common;

namespace Sds.Api.Controllers;

/// <summary>Denetim kayıtları: yalnızca okuma. Admin, Rektör ve Dekan görebilir.</summary>
[ApiController]
[Route("api/audit-logs")]
[Authorize(Policy = Policies.CanViewAuditLogs)]
public class AuditLogsController(AuditLogService audit) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> List(
        [FromQuery] AuditLogQuery query, CancellationToken ct) =>
        await audit.ListAsync(query, ct);

    [HttpGet("{id:long}")]
    public async Task<ActionResult<AuditLogDto>> Get(long id, CancellationToken ct) =>
        await audit.GetAsync(id, ct);
}
