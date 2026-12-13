using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Api.Controllers;

/// <summary>
/// Sınavın cevap anahtarı, optik verisi ve sonuçları. Okuma: sınavı görebilen herkes.
/// Değişiklik: derse atanmış öğretim elemanı (servis katmanında kontrol edilir).
/// </summary>
[ApiController]
[Route("api/exams/{sinavId:guid}")]
public class SinavNotlandirmaController(
    CevapAnahtarServisi cevapAnahtarlari, OptikIceAktarmaServisi optikIceAktarma, SonucServisi sonuclar,
    SinavServisi sinavlar, IExcelDisaAktarici excel, Sds.Application.Mapping.CevapAnahtarAyristirmaServisi ayristirici) : ControllerBase
{
    // ---------- Cevap anahtarı ----------

    [HttpGet("answer-keys")]
    public async Task<ActionResult<List<CevapAnahtarDto>>> CevapAnahtarlariListele(Guid sinavId, CancellationToken ct) =>
        await cevapAnahtarlari.ListeleAsync(sinavId, ct);

    /// <summary>Cevap anahtarının bütün sürümleri (3.5).</summary>
    [HttpGet("answer-keys/versions")]
    public async Task<ActionResult<List<Sds.Application.Common.SurumDto>>> CevapAnahtarSurumleri(Guid sinavId, CancellationToken ct) =>
        await cevapAnahtarlari.SurumlerAsync(sinavId, ct);

    /// <summary>Yapay zekânın soru dosyasından çıkardığı anahtar taslağı (4.1); yoksa 204.</summary>
    [HttpGet("answer-key-draft")]
    public async Task<ActionResult<Sds.Application.Mapping.CevapAnahtarTaslakDto>> TaslakGetir(Guid sinavId, CancellationToken ct) =>
        await ayristirici.GetirAsync(sinavId, ct) is { } d ? d : NoContent();

    /// <summary>Soru dosyasını yapay zekâyla ayrıştırır: numara, metin, şıklar, cevap, puan. Anahtar kesinleşmez.</summary>
    [HttpPost("answer-key-draft/parse")]
    /// <param name="taranmisOnaylamaBelgesi">Taranmış PDF'in kişisel veri içermediği onayı (4.3); yoksa 400.</param>
    public async Task<ActionResult<Sds.Application.Mapping.CevapAnahtarTaslakDto>> TaslakAyristir(Guid sinavId,
        [FromQuery] bool taranmisOnaylamaBelgesi, CancellationToken ct) =>
        await ayristirici.AyristirAsync(sinavId, taranmisOnaylamaBelgesi, ct);

    /// <summary>Taslağı düzeltir (yanlış ayrıştırılan cevap, puan, metin).</summary>
    [HttpPut("answer-key-draft")]
    public async Task<ActionResult<Sds.Application.Mapping.CevapAnahtarTaslakDto>> TaslakDuzenle(Guid sinavId,
        Sds.Application.Mapping.CevapAnahtarTaslakIstegi istek, CancellationToken ct) =>
        await ayristirici.GuncelleAsync(sinavId, istek, ct);

    /// <summary>Taslağı onaylar; A kitapçığının cevap anahtarı olarak kaydedilir.</summary>
    [HttpPost("answer-key-draft/approve")]
    public async Task<ActionResult<Sds.Application.Mapping.CevapAnahtarTaslakDto>> TaslakOnayla(Guid sinavId, CancellationToken ct) =>
        await ayristirici.OnaylaAsync(sinavId, ct);

    /// <summary>Cevap anahtarını eski bir sürüme döndürür (3.5); yeni sürüm olarak kaydedilir.</summary>
    [HttpPost("answer-keys/{kitapcik}/versions/{surum:int}/restore")]
    public async Task<ActionResult<CevapAnahtarDto>> CevapAnahtariGeriYukle(Guid sinavId, string kitapcik, int surum, CancellationToken ct) =>
        await cevapAnahtarlari.SurumGeriYukleAsync(sinavId, kitapcik, surum, ct);

    [HttpPut("answer-keys/{kitapcik}")]
    public async Task<ActionResult<CevapAnahtarDto>> CevapAnahtariAyarla(
        Guid sinavId, string kitapcik, CevapAnahtarIstegi istek, CancellationToken ct) =>
        await cevapAnahtarlari.AyarlaAsync(sinavId, kitapcik, istek, ct);

    [HttpDelete("answer-keys/{kitapcik}")]
    public async Task<IActionResult> CevapAnahtariSil(Guid sinavId, string kitapcik, CancellationToken ct)
    {
        await cevapAnahtarlari.SilAsync(sinavId, kitapcik, ct);
        return NoContent();
    }

    // ---------- Optik veri ----------

    /// <summary>Optik okuyucu dosyasını yükler (multipart, alan adı "file"), öğrencileri eşleştirir ve puanlar.</summary>
    [HttpPost("optical-file")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(OptikIceAktarmaServisi.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<ActionResult<OptikIceAktarmaSonucDto>> OptikDosyaDosyaYukle(
        Guid sinavId, IFormFile dosya, CancellationToken ct)
    {
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        return await optikIceAktarma.IceAktarAsync(sinavId, dosya.FileName, dosya.ContentType, tampon.ToArray(), ct);
    }

    [HttpGet("optical-records")]
    public async Task<ActionResult<List<OptikKayitDto>>> OptikKayitlarListele(
        Guid sinavId, [FromQuery] EslestirmeDurumu? durum, CancellationToken ct) =>
        await sonuclar.KayitlarListeleAsync(sinavId, durum, ct);

    [HttpPut("optical-records/{kayitId:guid}")]
    public async Task<ActionResult<OptikKayitDto>> OptikKayitEslestir(
        Guid sinavId, Guid kayitId, OptikKayitEslestirmeIstegi istek, CancellationToken ct) =>
        await sonuclar.KayitEslestirAsync(sinavId, kayitId, istek, ct);

    /// <summary>Optikte okunmayan öğrencinin cevapları ekrandan girilir (elle eşleşmiş kayıt; sınav yeniden puanlanır).</summary>
    [HttpPost("optical-records/manual")]
    public async Task<ActionResult<OptikKayitDto>> ElleKayitEkle(Guid sinavId, ElleCevapIstegi istek, CancellationToken ct) =>
        await sonuclar.ElleKayitEkleAsync(sinavId, istek, ct);

    // ---------- Sonuçlar ----------

    [HttpPost("grade")]
    public async Task<ActionResult<NotlandirmaOzetDto>> Not(Guid sinavId, CancellationToken ct) =>
        await sonuclar.YenidenNotlaAsync(sinavId, ct);

    [HttpGet("results")]
    public async Task<ActionResult<List<SinavSonucDto>>> SonuclarListele(Guid sinavId, CancellationToken ct) =>
        await sonuclar.ListeleAsync(sinavId, ct);

    /// <summary>Sınav notları (OGRENCINO, ADSOYAD, SINAVNOTU, ...) Excel dosyası.</summary>
    [HttpGet("results/excel")]
    public async Task<IActionResult> SonuclarDisaaktar(Guid sinavId, CancellationToken ct)
    {
        var sinav = await sinavlar.GetirAsync(sinavId, ct);
        var baytlar = excel.SinavPuanlari(sinav, await sonuclar.ListeleAsync(sinavId, ct));
        return File(baytlar, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            FormUstBilgisi.DosyaAdi($"{sinav.DersKodu}-{sinav.Ad}-notlar.xlsx"));
    }

    [HttpGet("results/{sonucId:guid}")]
    public async Task<ActionResult<SinavSonucAyrintiDto>> SonucGetir(Guid sinavId, Guid sonucId, CancellationToken ct) =>
        await sonuclar.GetirAsync(sinavId, sonucId, ct);
}
