using Microsoft.AspNetCore.Mvc;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Api.Controllers;

/// <summary>
/// Sınıf listesi, açık uçlu sınav notları ve ek puanlar. Okuma: sınavı görebilen herkes.
/// Değişiklik: derse atanmış öğretim elemanı (servis katmanında kontrol edilir).
/// </summary>
[ApiController]
[Route("api/exams/{examId:guid}")]
public class SinavVeriController(
    SinifListesiServisi sinifListesi, AcikBitenPuanServisi acikBiten, DuzeltmeServisi duzeltmeler, SonucServisi sonuclar,
    PuanTabloServisi tablo)
    : ControllerBase
{
    // ---------- Sınıf listesi ----------

    [HttpGet("class-list")]
    public async Task<ActionResult<SinifListesiDto>> SinifListesiGetir(Guid sinavId, CancellationToken ct) =>
        await sinifListesi.GetirAsync(sinavId, ct);

    /// <summary>Sınıf listesi Excel'ini (multipart, alan adı "file") mevcut listeye ekler.</summary>
    [HttpPost("class-list")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SayfaTablosu.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<ActionResult<SinifListesiDto>> SinifListesiDosyaYukle(Guid sinavId, IFormFile dosya, CancellationToken ct) =>
        await sinifListesi.DosyaYukleAsync(sinavId, dosya.FileName, dosya.ContentType, await OkuAsync(dosya, ct), ct);

    [HttpDelete("class-list")]
    public async Task<ActionResult<SinifListesiDto>> SinifListesiTemizle(Guid sinavId, CancellationToken ct) =>
        await sinifListesi.TemizleAsync(sinavId, ct);

    /// <summary>Elle eşleştirmeyi ya da puanlamadan çıkarmayı geri alır.</summary>
    [HttpPost("optical-records/{recordId:guid}/reset")]
    public async Task<ActionResult<OptikKayitDto>> OptikKayitSifirla(Guid sinavId, Guid kayitId, CancellationToken ct) =>
        await sonuclar.KayitSifirlaAsync(sinavId, kayitId, ct);

    // ---------- Açık uçlu notlar ----------

    /// <summary>Not dosyası (OGRENCINO, ADSOYAD, SINAVNOTU; isteğe bağlı S1..Sn). Önceki notların yerini alır.</summary>
    [HttpPost("open-ended-scores")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SayfaTablosu.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<ActionResult<AcikBitenIceAktarmaSonucDto>> AcikBitenPuanlarDosyaYukle(Guid sinavId, IFormFile dosya, [FromForm] string? gerekce,
        CancellationToken ct) =>
        await acikBiten.IceAktarAsync(sinavId, dosya.FileName, dosya.ContentType, await OkuAsync(dosya, ct), gerekce, ct);

    [HttpPut("students/{studentId:guid}/score")]
    public async Task<IActionResult> AcikBitenPuanAyarla(Guid sinavId, Guid ogrenciId, AcikBitenPuanIstegi istek, CancellationToken ct)
    {
        await acikBiten.PuanAyarlaAsync(sinavId, ogrenciId, istek, ct);
        return NoContent();
    }

    /// <summary>Açık uçlu puan tablosu: öğrenci × soru (açık uçlu ve karma sınav).</summary>
    [HttpGet("score-grid")]
    public async Task<ActionResult<PuanTabloDto>> PuanTablosuGetir(Guid sinavId, CancellationToken ct) =>
        await tablo.GetirAsync(sinavId, ct);

    /// <summary>Puan tablosunu kaydeder. Tamamlanmış sınavda girilmiş puan değişirse gerekçe zorunlu.</summary>
    [HttpPut("score-grid")]
    public async Task<ActionResult<object>> PuanTablosuKaydet(Guid sinavId, PuanTabloIstegi istek, CancellationToken ct) =>
        new { degisen = await tablo.KaydetAsync(sinavId, istek, ct) };

    /// <summary>Puan değişikliği geçmişi (eski/yeni puan, gerekçe, kim, ne zaman).</summary>
    [HttpGet("score-changes")]
    public async Task<ActionResult<List<PuanDegisiklikDto>>> PuanDegisiklikleri(Guid sinavId, CancellationToken ct) =>
        await tablo.GecmisAsync(sinavId, ct);

    // ---------- Ek puanlar ----------

    [HttpGet("adjustments")]
    public async Task<ActionResult<List<PuanDuzeltmeDto>>> DuzeltmelerListele(Guid sinavId, CancellationToken ct) =>
        await duzeltmeler.ListeleAsync(sinavId, ct);

    [HttpPost("adjustments/bonus")]
    public async Task<ActionResult<DuzeltmeSonucDto>> BonusEkle(Guid sinavId, BonusIstegi istek, CancellationToken ct) =>
        await duzeltmeler.BonusEkleAsync(sinavId, istek, ct);

    /// <summary>Proje puanı dosyası (OGRENCINO, PROJENOTU). Önceki proje puanlarının yerini alır.</summary>
    [HttpPost("adjustments/project-scores")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SayfaTablosu.EnFazlaDosyaBaytlari + 64 * 1024)]
    public async Task<ActionResult<DuzeltmeSonucDto>> ProjePuanlariDosyaYukle(Guid sinavId, IFormFile dosya, CancellationToken ct) =>
        await duzeltmeler.ProjePuanlariIceAktarAsync(sinavId, dosya.FileName, await OkuAsync(dosya, ct), ct);

    [HttpDelete("adjustments/{adjustmentId:guid}")]
    public async Task<IActionResult> DuzeltmeSil(Guid sinavId, Guid duzeltmeId, [FromQuery] string? gerekce, CancellationToken ct)
    {
        await duzeltmeler.SilAsync(sinavId, duzeltmeId, ct, gerekce);
        return NoContent();
    }

    /// <summary>Tüm ek puanları ya da bir türü (Bonus, Project, Manual) kaldırır. Tamamlanmış sınavda gerekçe (reason) zorunlu.</summary>
    [HttpDelete("adjustments")]
    public async Task<IActionResult> DuzeltmelerTemizle(Guid sinavId, [FromQuery] DuzeltmeCesiti? cesit, [FromQuery] string? gerekce, CancellationToken ct)
    {
        await duzeltmeler.TemizleAsync(sinavId, cesit, ct, gerekce);
        return NoContent();
    }

    private static async Task<byte[]> OkuAsync(IFormFile dosya, CancellationToken ct)
    {
        using var tampon = new MemoryStream();
        await dosya.CopyToAsync(tampon, ct);
        return tampon.ToArray();
    }
}
