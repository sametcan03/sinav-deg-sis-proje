using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.OpticalTemplates;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Core.Enums;
using Sds.Web.Infrastructure;
using Sds.Web.Models;
using Sds.Web.Security;

namespace Sds.Web.Controllers;

/// <summary>
/// Sınav iş akışı: sınav ve sorular, cevap anahtarı, optik veri, sonuçlar, kazanım eşleştirme ve rapor.
/// Görme ve değiştirme yetkileri servis katmanında uygulanır (derse atanmış öğretim elemanı değiştirir).
/// </summary>
public class ExamsController(
    ExamService exams,
    CourseService courses,
    CourseScope scope,
    OpticalTemplateService templates,
    AnswerKeyService answerKeys,
    OpticalImportService opticalImport,
    ResultService results,
    ExamPaperService papers,
    OutcomeMappingService mapping,
    OutcomeService outcomes,
    ReportService reports,
    IReportPdfRenderer pdf,
    IAiClient ai,
    IExcelExporter excel,
    ExcelForms forms,
    ScoreGridService grid,
    AnswerKeyParseService parser,
    Sds.Application.Improvements.ImprovementService improvements) : Controller
{
    private const string ImportResultKey = "optical-import";

    // ---------- Liste ve oluşturma ----------

    public async Task<IActionResult> Index(ExamStatus? status, CancellationToken ct)
    {
        var list = await exams.ListAsync(null, ct);
        if (status is { } s)
            list = list.Where(e => e.Status == s.ToString()).ToList();
        ViewData["Status"] = status;
        return View(list);
    }

    public async Task<IActionResult> Create(Guid? courseId, CancellationToken ct) =>
        View(await FormAsync(null, null, courseId, ct));

    [HttpPost]
    public async Task<IActionResult> Create(CreateExamRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(await FormAsync(null, request, request.CourseId, ct));
        var created = await exams.CreateAsync(request, ct);
        TempData.Flash(FlashKind.Success, "Sınav oluşturuldu." + (created.QuestionsReady
            ? " Sorular ve puanlar otomatik oluşturuldu."
            : " Soru puanlarını girmeyi unutmayın."));
        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    // ---------- Genel ----------

    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        return View(new ExamDetailsViewModel(exam, await FormAsync(exam, null, exam.CourseId, ct)));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, ExamRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return FlashErrors(id);
        await exams.UpdateAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Sınav bilgileri kaydedildi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Questions(Guid id, ExamQuestionsRequest request, CancellationToken ct)
    {
        await exams.SetQuestionsAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, "Sorular kaydedildi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Status(Guid id, string operation, string? reference, CancellationToken ct)
    {
        string message;
        switch (operation)
        {
            case "complete":
                await exams.CompleteAsync(id, ct);
                message = "Sınav tamamlandı.";
                break;
            case "reopen":
                await exams.ReopenAsync(id, ct);
                message = "Sınav taslağa döndürüldü.";
                break;
            case "lock":
                await exams.LockAsync(id, ct);
                message = "Sınav kilitlendi; artık değiştirilemez.";
                break;
            case "unlock":
                await exams.UnlockAsync(id, ct);
                message = "Kilit açıldı.";
                break;
            case "archive":
                if (string.IsNullOrWhiteSpace(reference))
                    throw new BadRequestException("Arşiv referansı girilmeli.");
                await exams.ArchiveAsync(id, new ArchiveExamRequest { Reference = reference }, ct);
                message = "Sınav arşivlendi.";
                break;
            default:
                throw new BadRequestException("Geçersiz işlem.");
        }
        TempData.Flash(FlashKind.Success, message);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        await exams.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, $"\"{exam.Name}\" silindi.");
        return RedirectToAction("Details", "Courses", new { id = exam.CourseId });
    }

    // ---------- Cevap anahtarı ----------

    public async Task<IActionResult> AnswerKey(Guid id, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        var keys = (await answerKeys.ListAsync(id, ct)).ToDictionary(k => k.Booklet);
        var optionCount = exam.OpticalTemplateId is { } t ? (await templates.GetAsync(t, ct)).OptionCount : 5;
        var booklets = Enumerable.Range(0, exam.BookletCount).Select(i => ((char)('A' + i)).ToString()).ToList();
        return View(new AnswerKeyPageViewModel(exam, booklets, keys, optionCount, await results.ListRecordsAsync(id, null, ct),
            await parser.GetAsync(id, ct), ai.IsConfigured));
    }

    // ---------- 4.1 Soru dosyasından anahtar ayrıştırma ----------

    [HttpPost]
    public async Task<IActionResult> ParseKey(Guid id, bool confirmScannedDocument, CancellationToken ct)
    {
        Sds.Application.Mapping.AnswerKeyDraftDto draft;
        try { draft = await parser.ParseAsync(id, confirmScannedDocument, ct); }
        catch (Sds.Application.Common.AiConfirmationRequiredException ex)
        {
            // 4.3 Taranmış PDF: öğretim elemanının onayı istenir (formda onay kutusu çıkar).
            TempData.Flash(FlashKind.Info, ex.Message);
            TempData["ScanConfirm"] = true;
            return RedirectToAction(nameof(AnswerKey), new { id });
        }
        TempData.Flash(draft.Warnings.Count > 0 ? FlashKind.Info : FlashKind.Success,
            "Soru dosyası ayrıştırıldı; anahtar onaylanana kadar kesinleşmez." + (draft.Warnings.Count > 0 ? " " + draft.Warnings[0] : ""));
        return RedirectToAction(nameof(AnswerKey), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> EditKeyDraft(Guid id, Dictionary<int, string?> answers, Dictionary<int, decimal?> points,
        Dictionary<int, string?>? options, string? approve, CancellationToken ct)
    {
        await parser.UpdateAsync(id, new AnswerKeyDraftRequest
        {
            Questions = answers.Select(a => new DraftQuestionEdit
            {
                Number = a.Key, Answer = a.Value, Points = points.GetValueOrDefault(a.Key),
                Options = options?.GetValueOrDefault(a.Key) is { } o ? o.Split('|', StringSplitOptions.TrimEntries).ToList() : null
            }).ToList()
        }, ct);
        if (approve is not null)
        {
            await parser.ApproveAsync(id, ct);
            TempData.Flash(FlashKind.Success, "Taslak onaylandı; A kitapçığının cevap anahtarı kaydedildi.");
        }
        else
            TempData.Flash(FlashKind.Success, "Taslak düzeltmesi kaydedildi.");
        return RedirectToAction(nameof(AnswerKey), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> AnswerKey(Guid id, string booklet, AnswerKeyForm form, Guid? opticalRecordId, CancellationToken ct)
    {
        List<int>? order = null;
        if (!string.IsNullOrWhiteSpace(form.QuestionOrder))
        {
            var parts = form.QuestionOrder.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries);
            order = parts.Select(p => int.TryParse(p, out var n) ? n : throw new BadRequestException($"Soru sırasında geçersiz değer: {p}")).ToList();
        }
        var saved = await answerKeys.SetAsync(id, booklet,
            new AnswerKeyRequest { Answers = form.Answers.Select(a => a ?? "").ToList(), QuestionOrder = order }, ct);
        // Anahtar, öğrenci numarası olmayan bir optik satırdan (cevap anahtarı formu) seçildiyse o satır puanlamadan çıkarılır.
        if (opticalRecordId is { } recordId)
        {
            var record = (await results.ListRecordsAsync(id, null, ct)).FirstOrDefault(r => r.Id == recordId);
            if (record is { StudentId: null } && record.MatchStatus != nameof(MatchStatus.Ignored))
                await results.MatchRecordAsync(id, recordId, new OpticalRecordMatchRequest { Ignore = true }, ct);
        }
        var canceled = saved.Answers.Count(a => a.Length == 0);
        TempData.Flash(FlashKind.Success, $"{saved.Booklet} kitapçığının cevap anahtarı kaydedildi." +
            (canceled > 0 ? $" {canceled} soru iptal (boş) olarak işaretli." : ""));
        return this.ReturnOr(RedirectToAction(nameof(AnswerKey), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteAnswerKey(Guid id, string booklet, CancellationToken ct)
    {
        await answerKeys.DeleteAsync(id, booklet, ct);
        TempData.Flash(FlashKind.Success, $"{booklet} kitapçığının cevap anahtarı silindi.");
        return this.ReturnOr(RedirectToAction(nameof(AnswerKey), new { id }));
    }

    // ---------- Optik veri ----------

    public async Task<IActionResult> Optical(Guid id, MatchStatus? status, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        var last = TempData[ImportResultKey] is string json ? JsonSerializer.Deserialize<OpticalImportResultDto>(json) : null;
        return View(new OpticalPageViewModel(exam, await results.ListRecordsAsync(id, status, ct), status, last));
    }

    [HttpPost]
    [RequestSizeLimit(OpticalImportService.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> Optical(Guid id, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            TempData.Flash(FlashKind.Error, "Bir optik dosya seçin.");
            return this.ReturnOr(RedirectToAction(nameof(Optical), new { id }));
        }
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var result = await opticalImport.ImportAsync(id, file.FileName, file.ContentType, buffer.ToArray(), ct);
        TempData[ImportResultKey] = JsonSerializer.Serialize(result);
        TempData.Flash(FlashKind.Success, $"{result.RowCount} satır okundu, {result.GradedCount} öğrenci puanlandı.");
        return this.ReturnOr(RedirectToAction(nameof(Optical), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> MatchRecord(Guid id, Guid recordId, OpticalRecordMatchRequest request, CancellationToken ct)
    {
        var record = await results.MatchRecordAsync(id, recordId, request, ct);
        TempData.Flash(FlashKind.Success, request.Ignore
            ? $"Satır {record.RowNumber} puanlamadan çıkarıldı."
            : $"Satır {record.RowNumber}, {record.StudentNo} ile eşleştirildi ve puanlandı.");
        return this.ReturnOr(RedirectToAction(nameof(Optical), new { id }));
    }

    /// <summary>Optikte okunmayan öğrencinin cevapları ekrandan girilir.</summary>
    [HttpPost]
    public async Task<IActionResult> ManualAnswers(Guid id, ManualAnswerRequest request, CancellationToken ct)
    {
        var record = await results.AddManualRecordAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, $"{record.StudentNo} {record.StudentName} için cevaplar girildi ve puanlandı.");
        return this.ReturnOr(RedirectToAction(nameof(Optical), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteManualAnswers(Guid id, Guid recordId, CancellationToken ct)
    {
        var record = await results.ResetRecordAsync(id, recordId, ct);
        TempData.Flash(FlashKind.Success, $"{record.RawStudentNo} için ekrandan girilen cevaplar silindi.");
        return this.ReturnOr(RedirectToAction(nameof(Optical), new { id }));
    }

    // ---------- Puan tablosu (açık uçlu ve karma) ----------

    public async Task<IActionResult> Scores(Guid id, CancellationToken ct) =>
        View(new ScoreGridPageViewModel(await exams.GetAsync(id, ct), await grid.GetAsync(id, ct)));

    /// <summary>Tablo: s[öğrenciId] = virgülle değil, soru sırasıyla ayrı alanlar (s[öğrenci][i]); boş = girilmedi.</summary>
    [HttpPost]
    public async Task<IActionResult> Scores(Guid id, Dictionary<Guid, List<string?>> s, string? reason, CancellationToken ct)
    {
        var rows = s.Select(kv => new ScoreGridRowRequest
        {
            StudentId = kv.Key,
            Scores = kv.Value.Select(v => SheetTable.TryParseScore(v ?? "", out var x) ? x
                : throw new BadRequestException($"Geçersiz puan: {v}")).ToList()
        }).ToList();
        var changed = await grid.SaveAsync(id, new ScoreGridRequest { Rows = rows, Reason = reason }, ct);
        TempData.Flash(FlashKind.Success, changed == 0 ? "Puanlar kaydedildi." : $"Puanlar kaydedildi; {changed} değişiklik geçmişe yazıldı.");
        return RedirectToAction(nameof(Scores), new { id });
    }

    /// <summary>Açık uçlu (karmada açık uçlu kısım) puanlarını Excel'den yükler (3.4); değişiklik varsa gerekçe zorunlu.</summary>
    [HttpPost]
    [RequestSizeLimit(SheetTable.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> UploadOpenScores(Guid id, IFormFile? file, string? reason, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new BadRequestException("Not dosyası (.xlsx) seçin.");
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var result = await HttpContext.RequestServices.GetRequiredService<OpenEndedScoreService>()
            .ImportAsync(id, file.FileName, file.ContentType, buffer.ToArray(), reason, ct);
        TempData.Flash(FlashKind.Success, $"{result.RowCount} satır okundu, {result.GradedCount} öğrencinin puanı yüklendi." +
            (result.Warnings.Count > 0 ? " " + string.Join(" ", result.Warnings.Take(3)) : ""));
        return RedirectToAction(nameof(Scores), new { id });
    }

    /// <summary>Cevap anahtarını eski bir sürüme döndürür (3.5).</summary>
    [HttpPost]
    public async Task<IActionResult> RestoreKey(Guid id, string booklet, int version, CancellationToken ct)
    {
        await answerKeys.RestoreVersionAsync(id, booklet, version, ct);
        TempData.Flash(FlashKind.Success, $"{booklet} kitapçığı v{version} cevaplarına döndü (yeni sürüm olarak kaydedildi).");
        return RedirectToAction(nameof(History), new { id });
    }

    /// <summary>Cevap anahtarı sürümleri ve puan değişikliği geçmişi.</summary>
    public async Task<IActionResult> History(Guid id, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        var versions = exam.Format == nameof(ExamFormat.OpenEnded) ? [] : await answerKeys.VersionsAsync(id, ct);
        return View(new ExamHistoryViewModel(exam, versions, await grid.HistoryAsync(id, ct)));
    }

    /// <summary>Öğrenci bazında çıktı başarısı ve örnek kâğıtlar (5.2, 5.3). anonim=true: toplu rapor görünümü.</summary>
    public async Task<IActionResult> Students(Guid id, bool anonim, CancellationToken ct) =>
        View(new StudentAnalysisPageViewModel(await exams.GetAsync(id, ct), await reports.BuildStudentAnalysisAsync(id, anonim, ct)));

    // ---------- Sonuçlar ----------

    public async Task<IActionResult> Results(Guid id, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        var report = await reports.BuildAsync(id, ct);
        return View(new ResultsPageViewModel(exam, await results.ListAsync(id, ct), report.Summary));
    }

    public async Task<IActionResult> Result(Guid id, Guid resultId, CancellationToken ct) =>
        View(new ResultDetailViewModel(await exams.GetAsync(id, ct), await results.GetAsync(id, resultId, ct),
            await reports.StudentOutcomesAsync(id, resultId, ct)));

    [HttpPost]
    public async Task<IActionResult> Regrade(Guid id, CancellationToken ct)
    {
        var summary = await results.RegradeAsync(id, ct);
        TempData.Flash(summary.Warnings.Count == 0 ? FlashKind.Success : FlashKind.Info,
            $"{summary.GradedCount} öğrenci yeniden puanlandı." +
            (summary.Warnings.Count > 0 ? "\n" + string.Join("\n", summary.Warnings.Take(10)) : ""));
        return RedirectToAction(nameof(Results), new { id });
    }

    // ---------- Kazanım eşleştirme ----------

    public async Task<IActionResult> Mapping(Guid id, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        ExamPaperDto? paper = null;
        try
        {
            paper = await papers.GetAsync(id, ct);
        }
        catch (NotFoundException)
        {
        }
        return View(new MappingPageViewModel(exam, await mapping.GetAsync(id, ct), paper, await outcomes.ListAsync(exam.CourseId, ct)));
    }

    [HttpPost]
    [RequestSizeLimit(ExamPaperService.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> Paper(Guid id, IFormFile? file, string? text, string? returnUrl, bool suggest, CancellationToken ct)
    {
        var back = Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action(nameof(Mapping), new { id })!;
        ExamPaperDto paper;
        if (file is { Length: > 0 })
        {
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, ct);
            paper = await papers.UploadAsync(id, file.FileName, buffer.ToArray(), ct);
        }
        else if (!string.IsNullOrWhiteSpace(text))
            paper = await papers.SetTextAsync(id, new ExamPaperTextRequest { Text = text }, ct);
        else
        {
            TempData.Flash(FlashKind.Error, "Bir dosya seçin ya da soruların metnini yapıştırın.");
            return Redirect(back);
        }
        TempData.Flash(FlashKind.Success, paper.ParsedQuestionCount > 0
            ? $"Sınav kağıdı kaydedildi; {paper.ParsedQuestionCount} soru okundu."
            : "Sınav kağıdı kaydedildi, ancak numaralı soru bulunamadı (\"1.\", \"2)\" gibi). Yapay zeka eşleştirmesi yine de kağıdı kullanır.");
        // Kağıt yüklenir yüklenmez yapay zekâ eşleştirmesi istenebilir (sihirbaz 5. adım).
        if (suggest)
            return await Suggest(id, false, false, back, ct);
        return Redirect(back);
    }

    [HttpPost]
    public async Task<IActionResult> DeletePaper(Guid id, CancellationToken ct)
    {
        await papers.DeleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Sınav kağıdı silindi.");
        return this.ReturnOr(RedirectToAction(nameof(Mapping), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> Suggest(Guid id, bool overwriteTopics, bool confirmScannedDocument, string? returnUrl, CancellationToken ct)
    {
        var back = Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Action(nameof(Mapping), new { id })!;
        ExamMappingDto result;
        try
        {
            result = await mapping.SuggestAsync(id, new SuggestMappingRequest
                { OverwriteTopics = overwriteTopics, ConfirmScannedDocument = confirmScannedDocument }, ct);
        }
        catch (Sds.Application.Common.AiConfirmationRequiredException ex)
        {
            TempData.Flash(FlashKind.Info, ex.Message);
            TempData["ScanConfirm"] = true;
            return Redirect(back);
        }
        catch (Sds.Application.Common.AppException ex) when (ex is Sds.Application.Common.BadRequestException or Sds.Application.Common.ServiceUnavailableException)
        {
            TempData.Flash(FlashKind.Error, ex.Message);
            return Redirect(back);
        }
        TempData.Flash(FlashKind.Success, result.SuggestedCount > 0
            ? $"Yapay zeka {result.SuggestedCount} eşleştirme önerdi. Kesikli çerçeveli kutuları kontrol edip kaydedin."
            : "Yapay zeka yeni bir eşleştirme önermedi; onaylı eşleştirmeler korunur.");
        return Redirect(back);
    }

    [HttpPost]
    public async Task<IActionResult> ApproveAll(Guid id, CancellationToken ct)
    {
        await mapping.ApproveAllAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Tüm öneriler onaylandı.");
        return this.ReturnOr(RedirectToAction(nameof(Mapping), new { id }));
    }

    [HttpPost]
    public async Task<IActionResult> QuestionOutcomes(Guid id, int number, List<Guid>? outcomeIds, string? topic,
        Guid? primary, Dictionary<Guid, decimal>? weights, CancellationToken ct)
    {
        // Seçilen çıktılar değiştiyse eski paylar geçersizdir: eşit bölünür (4.2).
        var ids = outcomeIds ?? [];
        var sameSet = weights is { Count: > 1 } && weights.Keys.ToHashSet().SetEquals(ids);
        await mapping.SetQuestionOutcomesAsync(id, number, new QuestionOutcomesRequest
        {
            OutcomeIds = ids, Topic = topic ?? "",
            PrimaryOutcomeId = primary is { } p && ids.Contains(p) ? p : null,
            Weights = sameSet && weights!.Values.Distinct().Count() > 1 ? weights : null
        }, ct);
        TempData.Flash(FlashKind.Success, $"{number}. sorunun kazanımları kaydedildi.");
        return Redirect(Url.Action(nameof(Mapping), new { id }) + $"#q{number}");
    }

    /// <summary>Tek bir yapay zekâ önerisini kabul eder ya da siler (4.2).</summary>
    [HttpPost]
    public async Task<IActionResult> DecideSuggestion(Guid id, int number, Guid outcomeId, bool accept, CancellationToken ct)
    {
        await mapping.DecideSuggestionAsync(id, number, outcomeId, accept, ct);
        TempData.Flash(FlashKind.Success, accept ? $"{number}. sorunun önerisi kabul edildi." : $"{number}. sorunun önerisi silindi.");
        return Redirect(Url.Action(nameof(Mapping), new { id }) + $"#q{number}");
    }

    // ---------- Rapor ----------

    public async Task<IActionResult> Report(Guid id, CancellationToken ct) =>
        View(new ReportPageViewModel(await exams.GetAsync(id, ct), await reports.BuildAsync(id, ct), ai.IsConfigured,
            await improvements.ListAsync(id, ct),
            await HttpContext.RequestServices.GetRequiredService<QuestionBankService>().HistoryForExamAsync(id, ct)));

    /// <summary>İyileştirme önerisine karar (6.1).</summary>
    [HttpPost]
    public async Task<IActionResult> Improvement(Guid id, Guid actionId, string decision, string? text, string? note, CancellationToken ct)
    {
        await improvements.DecideAsync(id, actionId, new Sds.Application.Improvements.ImprovementDecisionRequest
            { Decision = decision, Text = text, Note = note }, ct);
        TempData.Flash(FlashKind.Success, decision switch { "Accept" => "Öneri kabul edildi.", "Edit" => "Öneri düzenlenerek kabul edildi.", _ => "Öneri reddedildi." });
        return Redirect(Url.Action(nameof(Report), new { id }) + "#improvements");
    }

    /// <summary>Öğretim elemanının kendi değerlendirmesi (6.1).</summary>
    [HttpPost]
    public async Task<IActionResult> OwnEvaluation(Guid id, string text, string? rationale, int? outcomeNumber, string? questions, CancellationToken ct)
    {
        await improvements.AddOwnAsync(id, new Sds.Application.Improvements.OwnEvaluationRequest
        {
            Text = text ?? "", Rationale = rationale, OutcomeNumber = outcomeNumber,
            QuestionNumbers = (questions ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => int.TryParse(x, out var n) ? n : throw new BadRequestException($"Geçersiz soru numarası: {x}")).ToList()
        }, ct);
        TempData.Flash(FlashKind.Success, "Değerlendirmeniz kaydedildi.");
        return Redirect(Url.Action(nameof(Report), new { id }) + "#improvements");
    }

    [HttpPost]
    public async Task<IActionResult> Analysis(Guid id, CancellationToken ct)
    {
        await reports.GenerateAnalysisAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Yapay zeka yorumu oluşturuldu.");
        return Redirect(Url.Action(nameof(Report), new { id }) + "#analysis");
    }

    /// <summary>Sınav Başarısı Analiz ve Değerlendirme Formu (Excel).</summary>
    /// <param name="kimlikli">5.3 Toplu raporda öğrenci kimliği gizlidir; kimlikli liste açıkça istenir ve kayda geçer.</param>
    public async Task<IActionResult> ReportExcel(Guid id, bool kimlikli, CancellationToken ct)
    {
        var report = await reports.BuildAsync(id, ct);
        var bytes = excel.ExamAnalysis(forms.Header() with { Report = await Header(id, ct) }, report, await reports.BuildScoreSheetAsync(id, !kimlikli, ct));
        if (kimlikli)
            await HttpContext.RequestServices.GetRequiredService<Sds.Application.Audit.ExportAudit>()
                .IdentifiedAsync("Exam", id, "sınav analiz formu (Excel)", ct);
        return File(bytes, ExcelForms.ContentType, ExcelForms.FileName($"{report.Exam.CourseCode}-{report.Exam.Name}-analiz.xlsx"));
    }

    /// <summary>7.1 Word raporu.</summary>
    public async Task<IActionResult> ReportWord(Guid id, CancellationToken ct)
    {
        var report = await reports.BuildAsync(id, ct);
        var bytes = HttpContext.RequestServices.GetRequiredService<IWordReportRenderer>().ExamReport(report, await improvements.ListAsync(id, ct),
            await Header(id, ct));
        return File(bytes, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", ExcelForms.FileName($"{report.Exam.CourseCode}-{report.Exam.Name}-rapor.docx"));
    }

    public async Task<IActionResult> ReportPdf(Guid id, CancellationToken ct)
    {
        var report = await reports.BuildAsync(id, ct);
        var fileName = $"{report.Exam.CourseCode}-{report.Exam.Name}-rapor.pdf";
        return File(pdf.Render(report, await Header(id, ct)), "application/pdf", string.Join("_", fileName.Split(Path.GetInvalidFileNameChars())));
    }

    /// <summary>6.2 Öğrenci performansı raporu (PDF, Excel, Word). Toplu rapor kimliksizdir; kimlikli indirme kayda geçer.</summary>
    public async Task<IActionResult> StudentsFile(Guid id, string format, bool kimlikli, CancellationToken ct)
    {
        var report = await reports.BuildAsync(id, ct);
        var analysis = await reports.BuildStudentAnalysisAsync(id, !kimlikli, ct);
        var file = DocumentFile(ReportDocuments.StudentPerformance(await Header(id, ct), report.Exam, analysis), format);
        if (kimlikli)
            await HttpContext.RequestServices.GetRequiredService<Sds.Application.Audit.ExportAudit>()
                .IdentifiedAsync("Exam", id, $"öğrenci performansı raporu ({format})", ct);
        return file;
    }

    /// <summary>6.2 İyileştirme raporu (PDF, Excel, Word): öneriler, dayanakları ve kararlar.</summary>
    public async Task<IActionResult> ImprovementsFile(Guid id, string format, CancellationToken ct)
    {
        var report = await reports.BuildAsync(id, ct);
        return DocumentFile(ReportDocuments.Improvements(await Header(id, ct), report.Exam, await improvements.ListAsync(id, ct)), format);
    }

    private Task<ReportHeaderDto> Header(Guid examId, CancellationToken ct) =>
        HttpContext.RequestServices.GetRequiredService<ReportHeaderService>().ExamAsync(examId, ct);

    private FileContentResult DocumentFile(ReportDocument doc, string format)
    {
        var (bytes, type, name) = ReportFile.Render(HttpContext.RequestServices.GetRequiredService<IReportDocumentRenderer>(), doc, format);
        return File(bytes, type, name);
    }

    // ---------- Yardımcılar ----------

    private async Task<ExamFormViewModel> FormAsync(ExamDto? exam, ExamRequest? posted, Guid? courseId, CancellationToken ct)
    {
        var all = await courses.ListAsync(ct);
        var manageable = await scope.ManageableCourseIdsAsync(all.Select(c => c.Id).ToList(), ct);
        return new ExamFormViewModel(exam, await templates.ListAsync(ct),
            all.Where(c => manageable.Contains(c.Id)).OrderBy(c => c.Code).ToList(), posted, courseId);
    }

    private IActionResult FlashErrors(Guid id)
    {
        TempData.FlashFields(ModelState.Where(kv => kv.Value!.Errors.Count > 0).Select(kv => kv.Key));
        TempData.Flash(FlashKind.Error, string.Join("\n", ModelState
            .Where(kv => kv.Value!.Errors.Count > 0)
            .Select(kv => $"{FieldLabel(kv.Key)}: {kv.Value!.Errors[0].ErrorMessage}")));
        return RedirectToAction(nameof(Details), new { id });
    }

    private static string FieldLabel(string key) => key switch
    {
        nameof(ExamRequest.Name) => "Sınav adı",
        nameof(ExamRequest.ExamDate) => "Tarih",
        nameof(ExamRequest.QuestionCount) => "Soru sayısı",
        nameof(ExamRequest.MaxScore) => "Toplam puan",
        nameof(ExamRequest.BookletCount) => "Kitapçık sayısı",
        _ => key
    };
}
