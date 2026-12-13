using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Users;
using Sds.Core.Enums;

namespace Sds.Api.Controllers;

/// <summary>Şifre sıfırlama talepleri (Dekanlık Yönetimi ve Bölüm Başkanlığı, kendi kapsamındaki hesaplar için): listele, onayla (geçici şifre üretir), reddet.</summary>
[ApiController]
[Route("api/password-reset-requests")]
[Authorize(Policy = Politikalar.HesapYoneticisi)]
public class SifreSifirlamaIstekleriController(SifreSifirlamaIstekServisi sifirlarma) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<SifreSifirlamaIstekDto>>> Listele([FromQuery] SifirlamaIstekDurumu? durum, CancellationToken ct) =>
        await sifirlarma.ListeleAsync(durum, ct);

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<SifreSifirlamaOnaySonucu>> Onayla(Guid id, CancellationToken ct) =>
        await sifirlarma.OnaylaAsync(id, ct);

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<SifreSifirlamaIstekDto>> Reddet(Guid id, CancellationToken ct) =>
        await sifirlarma.ReddetAsync(id, ct);
}
