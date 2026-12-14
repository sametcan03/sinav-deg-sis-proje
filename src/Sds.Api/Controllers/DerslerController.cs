using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Api.Security;
using Sds.Application.Courses;

namespace Sds.Api.Controllers;

[ApiController]
[Route("api/courses")]
public class DerslerController(DersServisi dersler) : ControllerBase
{
    // Okuma: giriş yapmış herkes, ama yalnızca kendi kapsamındaki dersleri görür.
    [HttpGet]
    public async Task<ActionResult<List<DersDto>>> Listele(CancellationToken ct) =>
        await dersler.ListeleAsync(ct);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DersDto>> Getir(Guid id, CancellationToken ct) =>
        await dersler.GetirAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> Olustur(DersIstegi istek, CancellationToken ct)
    {
        var olusturulan = await dersler.OlusturAsync(istek, ct);
        return Created($"/api/courses/{olusturulan.Id}", olusturulan);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<ActionResult<DersDto>> Guncelle(Guid id, DersIstegi istek, CancellationToken ct) =>
        await dersler.GuncelleAsync(id, istek, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<IActionResult> Sil(Guid id, CancellationToken ct)
    {
        await dersler.SilAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/instructors")]
    [Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<ActionResult<DersDto>> OgretimElemaniEkle(
        Guid id, OgretimElemaniAtamaIstegi istek, CancellationToken ct) =>
        await dersler.OgretimElemaniEkleAsync(id, istek.KullaniciId, ct, istek.Rol);

    [HttpDelete("{id:guid}/instructors/{kullaniciId:guid}")]
    [Authorize(Policy = Politikalar.BolumBaskani)]
    public async Task<ActionResult<DersDto>> OgretimElemaniKaldir(Guid id, Guid kullaniciId, CancellationToken ct) =>
        await dersler.OgretimElemaniKaldirAsync(id, kullaniciId, ct);

    /// <summary>Sorumlu öğretim elemanı dersine yardımcı atar (servis katmanında kontrol edilir).</summary>
    [HttpPost("{id:guid}/assistants")]
    public async Task<ActionResult<DersDto>> YardimciEkle(Guid id, OgretimElemaniAtamaIstegi istek, CancellationToken ct) =>
        await dersler.YardimciEkleAsync(id, istek.KullaniciId, ct);

    /// <summary>Yardımcının yetkisini kaldırır: sorumlu öğretim elemanı ya da Bölüm Başkanlığı.</summary>
    [HttpDelete("{id:guid}/assistants/{kullaniciId:guid}")]
    public async Task<ActionResult<DersDto>> YardimciKaldir(Guid id, Guid kullaniciId, CancellationToken ct) =>
        await dersler.YardimciKaldirAsync(id, kullaniciId, ct);

    /// <summary>"Bölüm Başkanlığına Gönder" (yönerge §11): sorumlu öğretim elemanı raporları gönderir.</summary>
    [HttpPost("{id:guid}/report/submit")]
    public async Task<ActionResult<DersDto>> RaporuGonder(Guid id, CancellationToken ct) =>
        await dersler.RaporuGonderAsync(id, ct);

    /// <summary>Sorumlu öğretim elemanı gönderimi geri çeker; raporlar yeniden taslak olur.</summary>
    [HttpPost("{id:guid}/report/withdraw")]
    public async Task<ActionResult<DersDto>> RaporuGeriCek(Guid id, CancellationToken ct) =>
        await dersler.RaporuGeriCekAsync(id, ct);

    /// <summary>Bölüm Başkanlığı gönderilmiş raporlar için gerekçeyle revizyon ister.</summary>
    [HttpPost("{id:guid}/report/revision")]
    public async Task<ActionResult<DersDto>> RevizyonIste(Guid id, RevizyonIstegi istek, CancellationToken ct) =>
        await dersler.RevizyonIsteAsync(id, istek.Not, ct);
}
