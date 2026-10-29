using Microsoft.AspNetCore.Mvc;
using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Api.Controllers;

/// <summary>
/// Sınıf listesi, açık uçlu sınav notları ve ek puanlar. Okuma: sınavı görebilen herkes.
/// Değişiklik: Admin ya da derse atanmış öğretim üyesi (servis katmanında kontrol edilir).
/// </summary>
[ApiController]
[Route("api/exams/{examId:guid}")]
public class ExamDataController(
    ClassListService classList, OpenEndedScoreService openEnded, AdjustmentService adjustments, ResultService results)
    : ControllerBase
{
    // ---------- Sınıf listesi ----------

    [HttpGet("class-list")]
    public async Task<ActionResult<ClassListDto>> GetClassList(Guid examId, CancellationToken ct) =>
        await classList.GetAsync(examId, ct);

    /// <summary>Sınıf listesi Excel'ini (multipart, alan adı "file") mevcut listeye ekler.</summary>
    [HttpPost("class-list")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SheetTable.MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<ClassListDto>> UploadClassList(Guid examId, IFormFile file, CancellationToken ct) =>
        await classList.UploadAsync(examId, file.FileName, file.ContentType, await ReadAsync(file, ct), ct);

    [HttpDelete("class-list")]
    public async Task<ActionResult<ClassListDto>> ClearClassList(Guid examId, CancellationToken ct) =>
        await classList.ClearAsync(examId, ct);

    /// <summary>Elle eşleştirmeyi ya da puanlamadan çıkarmayı geri alır.</summary>
    [HttpPost("optical-records/{recordId:guid}/reset")]
    public async Task<ActionResult<OpticalRecordDto>> ResetOpticalRecord(Guid examId, Guid recordId, CancellationToken ct) =>
        await results.ResetRecordAsync(examId, recordId, ct);

    // ---------- Açık uçlu notlar ----------

    /// <summary>Not dosyası (OGRENCINO, ADSOYAD, SINAVNOTU; isteğe bağlı S1..Sn). Önceki notların yerini alır.</summary>
    [HttpPost("open-ended-scores")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SheetTable.MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<OpenEndedImportResultDto>> UploadOpenEndedScores(Guid examId, IFormFile file, CancellationToken ct) =>
        await openEnded.ImportAsync(examId, file.FileName, file.ContentType, await ReadAsync(file, ct), ct);

    [HttpPut("students/{studentId:guid}/score")]
    public async Task<IActionResult> SetOpenEndedScore(Guid examId, Guid studentId, OpenEndedScoreRequest request, CancellationToken ct)
    {
        await openEnded.SetScoreAsync(examId, studentId, request, ct);
        return NoContent();
    }

    // ---------- Ek puanlar ----------

    [HttpGet("adjustments")]
    public async Task<ActionResult<List<ScoreAdjustmentDto>>> ListAdjustments(Guid examId, CancellationToken ct) =>
        await adjustments.ListAsync(examId, ct);

    [HttpPost("adjustments/bonus")]
    public async Task<ActionResult<AdjustmentResultDto>> AddBonus(Guid examId, BonusRequest request, CancellationToken ct) =>
        await adjustments.AddBonusAsync(examId, request, ct);

    /// <summary>Proje puanı dosyası (OGRENCINO, PROJENOTU). Önceki proje puanlarının yerini alır.</summary>
    [HttpPost("adjustments/project-scores")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SheetTable.MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<AdjustmentResultDto>> UploadProjectScores(Guid examId, IFormFile file, CancellationToken ct) =>
        await adjustments.ImportProjectScoresAsync(examId, file.FileName, await ReadAsync(file, ct), ct);

    [HttpDelete("adjustments/{adjustmentId:guid}")]
    public async Task<IActionResult> DeleteAdjustment(Guid examId, Guid adjustmentId, CancellationToken ct)
    {
        await adjustments.DeleteAsync(examId, adjustmentId, ct);
        return NoContent();
    }

    /// <summary>Tüm ek puanları ya da bir türü (Bonus, Project, Manual) kaldırır.</summary>
    [HttpDelete("adjustments")]
    public async Task<IActionResult> ClearAdjustments(Guid examId, [FromQuery] AdjustmentKind? kind, CancellationToken ct)
    {
        await adjustments.ClearAsync(examId, kind, ct);
        return NoContent();
    }

    private static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
