using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Users;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = Politikalar.HesapYoneticisi)]
public class KullanicilarController(KullaniciServisi kullanicilar) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<KullaniciDto>>> Listele([FromQuery] string? arama, CancellationToken ct) =>
        await kullanicilar.ListeleAsync(arama, ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<KullaniciDto>> Getir(Guid id, CancellationToken ct) =>
        await kullanicilar.GetirAsync(id, ct);

    [HttpPost]
    public async Task<IActionResult> Olustur(KullaniciOlusturmaIstegi istek, CancellationToken ct)
    {
        var sonuc = await kullanicilar.OlusturAsync(istek, ct);
        return Created($"/api/users/{sonuc.Kullanici.Id}", sonuc);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<KullaniciDto>> Guncelle(Guid id, KullaniciGuncellemeIstegi istek, CancellationToken ct) =>
        await kullanicilar.GuncelleAsync(id, istek, ct);

    /// <summary>Şifreyi iptal eder; kişi yeni şifresini e-posta koduyla belirler (yöneticiye şifre gösterilmez).</summary>
    [HttpPost("{id:guid}/revoke-password")]
    public async Task<IActionResult> SifreIptal(Guid id, CancellationToken ct)
    {
        await kullanicilar.SifreIptalEtAsync(id, ct);
        return NoContent();
    }
}
