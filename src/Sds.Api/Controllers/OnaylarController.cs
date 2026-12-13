using Microsoft.AspNetCore.Mvc;
using Sds.Application.Approvals;
using Sds.Application.Courses;
using Sds.Application.OpticalTemplates;

namespace Sds.Api.Controllers;

/// <summary>Onay akışları: ders açma (Bölüm Başkanlığı onaylar) ve optik form (Dekanlık onaylar) talepleri.</summary>
[ApiController]
[Route("api/approvals")]
public class OnaylarController(OnayServisi onaylar) : ControllerBase
{
    public class DersAcikGovde : DersIstegi { public string? IstekNotu { get; init; } }
    public class OptikGovde : OptikSablonIstegi { public Guid? SablonId { get; init; } public string? IstekNotu { get; init; } }

    /// <summary>Onayıma düşen talepler (pendingOnly=true: yalnız bekleyenler).</summary>
    [HttpGet("inbox")]
    public async Task<ActionResult<List<OnayIstekDto>>> GelenKutusu([FromQuery] bool bekleyenYalniz, CancellationToken ct) =>
        await onaylar.GelenKutusuAsync(bekleyenYalniz, ct);

    [HttpGet("mine")]
    public async Task<ActionResult<List<OnayIstekDto>>> Benim(CancellationToken ct) => await onaylar.BenimAsync(ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OnayIstekDto>> Getir(Guid id, CancellationToken ct) => await onaylar.GetirAsync(id, ct);

    [HttpPost("course")]
    public async Task<ActionResult<OnayIstekDto>> DersTalebi(DersAcikGovde govde, CancellationToken ct) =>
        StatusCode(201, await onaylar.IstekDersiAsync(govde, govde.IstekNotu, ct));

    [HttpPost("optical-template")]
    public async Task<ActionResult<OnayIstekDto>> OptikTalebi(OptikGovde govde, CancellationToken ct) =>
        StatusCode(201, await onaylar.IstekOptikSablonAsync(govde.SablonId, govde, govde.IstekNotu, ct));

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<OnayIstekDto>> Onayla(Guid id, CancellationToken ct) => await onaylar.OnaylaAsync(id, ct);

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<OnayIstekDto>> Reddet(Guid id, OnayReddetmeIstegi govde, CancellationToken ct) =>
        await onaylar.ReddetAsync(id, govde.Gerekce, ct);

    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<OnayIstekDto>> IptalEt(Guid id, CancellationToken ct) => await onaylar.IptalEtAsync(id, ct);
}
