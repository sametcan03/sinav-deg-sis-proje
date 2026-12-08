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
[Route("api/exams/{examId:guid}")]
public class ExamGradingController(
    AnswerKeyService answerKeys, OpticalImportService opticalImport, ResultService results,
    ExamService exams, IExcelExporter excel, Sds.Application.Mapping.AnswerKeyParseService parser) : ControllerBase
{
    // ---------- Cevap anahtarı ----------

    [HttpGet("answer-keys")]
    public async Task<ActionResult<List<AnswerKeyDto>>> ListAnswerKeys(Guid examId, CancellationToken ct) =>
        await answerKeys.ListAsync(examId, ct);

    /// <summary>Cevap anahtarının bütün sürümleri (3.5).</summary>
    [HttpGet("answer-keys/versions")]
    public async Task<ActionResult<List<Sds.Application.Common.VersionDto>>> AnswerKeyVersions(Guid examId, CancellationToken ct) =>
        await answerKeys.VersionsAsync(examId, ct);

    /// <summary>Yapay zekânın soru dosyasından çıkardığı anahtar taslağı (4.1); yoksa 204.</summary>
    [HttpGet("answer-key-draft")]
    public async Task<ActionResult<Sds.Application.Mapping.AnswerKeyDraftDto>> GetDraft(Guid examId, CancellationToken ct) =>
        await parser.GetAsync(examId, ct) is { } d ? d : NoContent();

    /// <summary>Soru dosyasını yapay zekâyla ayrıştırır: numara, metin, şıklar, cevap, puan. Anahtar kesinleşmez.</summary>
    [HttpPost("answer-key-draft/parse")]
    /// <param name="confirmScannedDocument">Taranmış PDF'in kişisel veri içermediği onayı (4.3); yoksa 400.</param>
    public async Task<ActionResult<Sds.Application.Mapping.AnswerKeyDraftDto>> ParseDraft(Guid examId,
        [FromQuery] bool confirmScannedDocument, CancellationToken ct) =>
        await parser.ParseAsync(examId, confirmScannedDocument, ct);

    /// <summary>Taslağı düzeltir (yanlış ayrıştırılan cevap, puan, metin).</summary>
    [HttpPut("answer-key-draft")]
    public async Task<ActionResult<Sds.Application.Mapping.AnswerKeyDraftDto>> EditDraft(Guid examId,
        Sds.Application.Mapping.AnswerKeyDraftRequest request, CancellationToken ct) =>
        await parser.UpdateAsync(examId, request, ct);

    /// <summary>Taslağı onaylar; A kitapçığının cevap anahtarı olarak kaydedilir.</summary>
    [HttpPost("answer-key-draft/approve")]
    public async Task<ActionResult<Sds.Application.Mapping.AnswerKeyDraftDto>> ApproveDraft(Guid examId, CancellationToken ct) =>
        await parser.ApproveAsync(examId, ct);

    /// <summary>Cevap anahtarını eski bir sürüme döndürür (3.5); yeni sürüm olarak kaydedilir.</summary>
    [HttpPost("answer-keys/{booklet}/versions/{version:int}/restore")]
    public async Task<ActionResult<AnswerKeyDto>> RestoreAnswerKey(Guid examId, string booklet, int version, CancellationToken ct) =>
        await answerKeys.RestoreVersionAsync(examId, booklet, version, ct);

    [HttpPut("answer-keys/{booklet}")]
    public async Task<ActionResult<AnswerKeyDto>> SetAnswerKey(
        Guid examId, string booklet, AnswerKeyRequest request, CancellationToken ct) =>
        await answerKeys.SetAsync(examId, booklet, request, ct);

    [HttpDelete("answer-keys/{booklet}")]
    public async Task<IActionResult> DeleteAnswerKey(Guid examId, string booklet, CancellationToken ct)
    {
        await answerKeys.DeleteAsync(examId, booklet, ct);
        return NoContent();
    }

    // ---------- Optik veri ----------

    /// <summary>Optik okuyucu dosyasını yükler (multipart, alan adı "file"), öğrencileri eşleştirir ve puanlar.</summary>
    [HttpPost("optical-file")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(OpticalImportService.MaxFileBytes + 64 * 1024)]
    public async Task<ActionResult<OpticalImportResultDto>> UploadOpticalFile(
        Guid examId, IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return await opticalImport.ImportAsync(examId, file.FileName, file.ContentType, buffer.ToArray(), ct);
    }

    [HttpGet("optical-records")]
    public async Task<ActionResult<List<OpticalRecordDto>>> ListOpticalRecords(
        Guid examId, [FromQuery] MatchStatus? status, CancellationToken ct) =>
        await results.ListRecordsAsync(examId, status, ct);

    [HttpPut("optical-records/{recordId:guid}")]
    public async Task<ActionResult<OpticalRecordDto>> MatchOpticalRecord(
        Guid examId, Guid recordId, OpticalRecordMatchRequest request, CancellationToken ct) =>
        await results.MatchRecordAsync(examId, recordId, request, ct);

    /// <summary>Optikte okunmayan öğrencinin cevapları ekrandan girilir (elle eşleşmiş kayıt; sınav yeniden puanlanır).</summary>
    [HttpPost("optical-records/manual")]
    public async Task<ActionResult<OpticalRecordDto>> AddManualRecord(Guid examId, ManualAnswerRequest request, CancellationToken ct) =>
        await results.AddManualRecordAsync(examId, request, ct);

    // ---------- Sonuçlar ----------

    [HttpPost("grade")]
    public async Task<ActionResult<GradingSummaryDto>> Grade(Guid examId, CancellationToken ct) =>
        await results.RegradeAsync(examId, ct);

    [HttpGet("results")]
    public async Task<ActionResult<List<ExamResultDto>>> ListResults(Guid examId, CancellationToken ct) =>
        await results.ListAsync(examId, ct);

    /// <summary>Sınav notları (OGRENCINO, ADSOYAD, SINAVNOTU, ...) Excel dosyası.</summary>
    [HttpGet("results/excel")]
    public async Task<IActionResult> ExportResults(Guid examId, CancellationToken ct)
    {
        var exam = await exams.GetAsync(examId, ct);
        var bytes = excel.ExamScores(exam, await results.ListAsync(examId, ct));
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            FormHeader.FileName($"{exam.CourseCode}-{exam.Name}-notlar.xlsx"));
    }

    [HttpGet("results/{resultId:guid}")]
    public async Task<ActionResult<ExamResultDetailDto>> GetResult(Guid examId, Guid resultId, CancellationToken ct) =>
        await results.GetAsync(examId, resultId, ct);
}
