using Microsoft.AspNetCore.Mvc;
using Sds.Application.Approvals;
using Sds.Application.Courses;
using Sds.Application.OpticalTemplates;

namespace Sds.Api.Controllers;

/// <summary>Onay akışları: ders açma (Bölüm Başkanlığı onaylar) ve optik form (Dekanlık onaylar) talepleri.</summary>
[ApiController]
[Route("api/approvals")]
public class ApprovalsController(ApprovalService approvals) : ControllerBase
{
    public class CourseOpenBody : CourseRequest { public string? RequestNote { get; init; } }
    public class OpticalBody : OpticalTemplateRequest { public Guid? TemplateId { get; init; } public string? RequestNote { get; init; } }

    /// <summary>Onayıma düşen talepler (pendingOnly=true: yalnız bekleyenler).</summary>
    [HttpGet("inbox")]
    public async Task<ActionResult<List<ApprovalRequestDto>>> Inbox([FromQuery] bool pendingOnly, CancellationToken ct) =>
        await approvals.InboxAsync(pendingOnly, ct);

    [HttpGet("mine")]
    public async Task<ActionResult<List<ApprovalRequestDto>>> Mine(CancellationToken ct) => await approvals.MineAsync(ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApprovalRequestDto>> Get(Guid id, CancellationToken ct) => await approvals.GetAsync(id, ct);

    [HttpPost("course")]
    public async Task<ActionResult<ApprovalRequestDto>> RequestCourse(CourseOpenBody body, CancellationToken ct) =>
        StatusCode(201, await approvals.RequestCourseAsync(body, body.RequestNote, ct));

    [HttpPost("optical-template")]
    public async Task<ActionResult<ApprovalRequestDto>> RequestOptical(OpticalBody body, CancellationToken ct) =>
        StatusCode(201, await approvals.RequestOpticalTemplateAsync(body.TemplateId, body, body.RequestNote, ct));

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<ApprovalRequestDto>> Approve(Guid id, CancellationToken ct) => await approvals.ApproveAsync(id, ct);

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<ApprovalRequestDto>> Reject(Guid id, ApprovalRejectRequest body, CancellationToken ct) =>
        await approvals.RejectAsync(id, body.Reason, ct);

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<ApprovalRequestDto>> Cancel(Guid id, CancellationToken ct) => await approvals.CancelAsync(id, ct);
}
