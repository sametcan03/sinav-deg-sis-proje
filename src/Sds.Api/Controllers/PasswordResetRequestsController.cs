using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Users;
using Sds.Core.Enums;

namespace Sds.Api.Controllers;

/// <summary>Şifre sıfırlama talepleri (Dekanlık Yönetimi ve Bölüm Başkanlığı, kendi kapsamındaki hesaplar için): listele, onayla (geçici şifre üretir), reddet.</summary>
[ApiController]
[Route("api/password-reset-requests")]
[Authorize(Policy = Policies.AccountManager)]
public class PasswordResetRequestsController(PasswordResetRequestService resets) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<PasswordResetRequestDto>>> List([FromQuery] ResetRequestStatus? status, CancellationToken ct) =>
        await resets.ListAsync(status, ct);

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<PasswordResetApprovalResult>> Approve(Guid id, CancellationToken ct) =>
        await resets.ApproveAsync(id, ct);

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<PasswordResetRequestDto>> Reject(Guid id, CancellationToken ct) =>
        await resets.RejectAsync(id, ct);
}
