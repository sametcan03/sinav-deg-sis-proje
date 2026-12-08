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

namespace Sds.Web.Controllers;

/// <summary>
/// Sınav girişi sihirbazı (ders sayfasındaki "Yeni Sınav Girişi" / "Sınavı Düzenle").
/// Çoktan seçmeli: Dosya Yükleme → Cevap Anahtarı → Veri Eşleştirme → Not Düzenleme → Öğrenme Çıktıları.
/// Açık uçlu: Sınıf Listesi → Soru Sayısı → Not Yükleme → Not Düzenleme → Öğrenme Çıktıları.
/// Her adım mevcut servisleri kullanır; yetki ve kurallar servis katmanındadır.
/// </summary>
public class WizardController(
    ExamService exams,
    CourseService courses,
    OpticalTemplateService templates,
    AnswerKeyService answerKeys,
    OpticalImportService optical,
    ResultService results,
    ClassListService classList,
    AdjustmentService adjustments,
    OpenEndedScoreService openEnded,
    OutcomeMappingService mapping,
    OutcomeService outcomes,
    ExamPaperService papers,
    ReportService reports,
    TermReportService terms,
    IExcelExporter excel) : Controller
{
    public static readonly string[] McSteps = ["Dosya Yükleme", "Cevap Anahtarı", "Veri Eşleştirme", "Not Düzenleme", "Öğrenme Çıktıları"];
    public static readonly string[] OeSteps = ["Sınıf Listesi", "Soru Sayısı", "Not Yükleme", "Not Düzenleme", "Öğrenme Çıktıları"];

    // ---------- Başlat ----------

    /// <summary>Ders sayfasındaki seçimle yeni sınav oluşturur ve sihirbazın ilk adımına gider.</summary>
    [HttpPost]
    public async Task<IActionResult> Start(Guid courseId, ExamType type, ExamFormat format, CancellationToken ct)
    {
        var mc = format is ExamFormat.MultipleChoice or ExamFormat.Mixed;
        Guid? templateId = null;
        if (mc)
        {
            templateId = (await templates.ListAsync(ct)).FirstOrDefault(t => t.IsActive)?.Id
                ?? throw new BadRequestException("Çoktan seçmeli sınav için önce yönetici bir optik şablon tanımlamalı.");
        }
        var sameType = (await exams.ListAsync(courseId, ct)).Count(e => e.Type == type.ToString());
        var name = Ui.ExamType(type.ToString()) + (sameType > 0 ? $" {sameType + 1}" : "");

        var created = await exams.CreateAsync(new CreateExamRequest
        {
            CourseId = courseId,
            Name = name,
            ExamDate = DateOnly.FromDateTime(DateTime.Today),
            Type = type,
            Format = format,
            QuestionCount = format == ExamFormat.Mixed ? 20 : mc ? 20 : 10,
            MultipleChoiceCount = format == ExamFormat.Mixed ? 15 : null,
            MaxScore = 100,
            BookletCount = 1,
            DistributePointsDynamically = true,
            OpticalTemplateId = templateId
        }, ct);
        // Karma sınav sihirbaz yerine sınav sayfalarında yürür (optik + puan tablosu).
        if (format == ExamFormat.Mixed)
            return RedirectToAction("Details", "Exams", new { id = created.Id });
        return RedirectToAction(nameof(Index), new { id = created.Id, step = 1 });
    }

    // ---------- Adımlar ----------

    public async Task<IActionResult> Index(Guid id, int? step, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        if (exam.Format == nameof(ExamFormat.Mixed))
            return RedirectToAction("Details", "Exams", new { id });
        var course = await courses.GetAsync(exam.CourseId, ct);
        var mc = exam.Format == nameof(ExamFormat.MultipleChoice);

        var records = mc ? await results.ListRecordsAsync(id, null, ct) : [];
        var roster = await classList.GetAsync(id, ct);
        var resultList = await results.ListAsync(id, ct);
        var keys = mc ? await answerKeys.ListAsync(id, ct) : [];
        var map = await mapping.GetAsync(id, ct);
        var opticalFile = mc ? await optical.GetFileAsync(id, ct) : null;

        var graded = resultList.Any(r => r.RawScore is not null);
        var mapped = map.ApprovedCount > 0 || exam.Status != nameof(ExamStatus.Draft);
        bool[] done = mc
            ? [opticalFile is not null,
               keys.Count == exam.BookletCount,
               records.Count > 0 && records.All(r => r.MatchStatus is not (nameof(MatchStatus.Unmatched) or nameof(MatchStatus.SuggestedMatch))),
               graded,
               mapped]
            : [roster.Students.Count > 0,
               roster.Students.Count > 0 || graded,
               graded,
               graded,
               mapped];
        var titles = mc ? McSteps : OeSteps;
        var steps = titles.Select((t, i) => new WizardStep(i + 1, t, done[i])).ToList();
        // Adım verilmezse ilk tamamlanmamış adım açılır.
        var current = Math.Clamp(step ?? (steps.FirstOrDefault(s => !s.Done)?.Number ?? 5), 1, 5);

        var model = new WizardViewModel
        {
            Exam = exam,
            Course = course,
            Step = current,
            Steps = steps,
            ClassList = roster,
            OpticalFile = opticalFile,
            Records = records,
            Results = resultList
        };

        switch (current)
        {
            case 1 when mc:
            case 3 when mc:
                model = With(model, template: exam.OpticalTemplateId is { } t ? await templates.GetAsync(t, ct) : null);
                break;
            case 2 when mc:
                var optionCount = exam.OpticalTemplateId is { } tid ? (await templates.GetAsync(tid, ct)).OptionCount : 5;
                var booklets = Enumerable.Range(0, exam.BookletCount).Select(i => ((char)('A' + i)).ToString()).ToList();
                model = With(model, keys: new AnswerKeyPageViewModel(exam, booklets, keys.ToDictionary(k => k.Booklet), optionCount, records));
                break;
            case 2:
            case 3 when !mc:
                model = With(model, paper: await TryPaperAsync(id, ct));
                break;
            case 4:
                var report = await reports.BuildAsync(id, ct);
                Dictionary<Guid, string> letters = [];
                if (exam.Type is nameof(ExamType.Final) or nameof(ExamType.Makeup))
                    letters = (await terms.BuildAsync(exam.CourseId, ct)).Students.ToDictionary(s => s.StudentId, s => s.Letter);
                model = With(model, summary: report.Summary, adjustments: await adjustments.ListAsync(id, ct), letters: letters);
                break;
            case 5:
                var optionCount5 = mc && exam.OpticalTemplateId is { } t5 ? (await templates.GetAsync(t5, ct)).OptionCount : 5;
                var booklets5 = Enumerable.Range(0, exam.BookletCount).Select(i => ((char)('A' + i)).ToString()).ToList();
                model = With(model,
                    keys: mc ? new AnswerKeyPageViewModel(exam, booklets5, keys.ToDictionary(k => k.Booklet), optionCount5, records) : null,
                    mapping: map, outcomes: await outcomes.ListAsync(exam.CourseId, ct), paper: await TryPaperAsync(id, ct));
                break;
        }

        ViewData["ReturnUrl"] = model.Url(current);
        return View(model);
    }

    // ---------- 1. adım: dosyalar ----------

    [HttpPost]
    [RequestSizeLimit(OpticalImportService.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> UploadOptical(Guid id, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new BadRequestException("Bir optik okuyucu dosyası seçin.");
        var data = await ReadAsync(file, ct);
        var exam = await exams.GetAsync(id, ct);

        // Henüz cevap anahtarı girilmediyse soru ve kitapçık sayısı dosyadan alınır.
        if (exam.OpticalTemplateId is { } templateId && (await answerKeys.ListAsync(id, ct)).Count == 0)
        {
            var (questions, booklets) = await optical.InspectAsync(templateId, data, ct);
            var count = questions ?? exam.QuestionCount;
            if (count != exam.QuestionCount || booklets != exam.BookletCount)
                await exams.UpdateAsync(id, ToRequest(exam, questionCount: count, bookletCount: booklets), ct);
        }

        var result = await optical.ImportAsync(id, file.FileName, file.ContentType, data, ct);
        exam = await exams.GetAsync(id, ct);
        TempData.Flash(FlashKind.Success,
            $"Optik dosya eklendi: {result.RowCount} satır, {exam.QuestionCount} soru, {exam.BookletCount} kitapçık." +
            (result.UnmatchedCount + result.SuggestedCount > 0 ? $" {result.UnmatchedCount + result.SuggestedCount} satır eşleştirme bekliyor." : ""));
        return Step(id, 1);
    }

    [HttpPost]
    public async Task<IActionResult> RemoveOptical(Guid id, CancellationToken ct)
    {
        await optical.RemoveAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Optik dosya kaldırıldı.");
        return Step(id, 1);
    }

    [HttpPost]
    [RequestSizeLimit(SheetTable.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> UploadClassList(Guid id, IFormFile? file, int step, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new BadRequestException("Bir sınıf listesi dosyası (.xlsx) seçin.");
        var list = await classList.UploadAsync(id, file.FileName, file.ContentType, await ReadAsync(file, ct), ct);
        TempData.Flash(FlashKind.Success, $"Sınıf listesi eklendi: {list.AddedCount} öğrenci." +
            (list.Warnings.Count > 0 ? "\n" + string.Join("\n", list.Warnings.Take(5)) : ""));
        return Step(id, step);
    }

    [HttpPost]
    public async Task<IActionResult> ClearClassList(Guid id, int step, CancellationToken ct)
    {
        await classList.ClearAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Sınıf listesi kaldırıldı.");
        return Step(id, step);
    }

    // ---------- Ayarlar (çoktan seçmelide 2., açık uçluda 2. adım) ----------

    [HttpPost]
    public async Task<IActionResult> Settings(Guid id, int questionCount, decimal maxScore, int? bookletCount, CancellationToken ct)
    {
        if (questionCount is < 1 or > 200)
            throw new BadRequestException("Soru sayısı 1 ile 200 arasında olmalı.", "questionCount");
        if (maxScore is <= 0 or > 1000)
            throw new BadRequestException("Maksimum puan 0 ile 1000 arasında olmalı.", "maxScore");
        var exam = await exams.GetAsync(id, ct);
        await exams.UpdateAsync(id, ToRequest(exam, questionCount, maxScore, bookletCount ?? exam.BookletCount), ct);
        TempData.Flash(FlashKind.Success, $"{questionCount} soru, maksimum {Ui.N(maxScore)} puan olarak tanımlandı.");
        return Step(id, 2);
    }

    // ---------- 3. adım: veri eşleştirme ----------

    [HttpPost]
    public async Task<IActionResult> Match(Guid id, Guid recordId, string? studentNo, string? fullName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(studentNo))
            throw new BadRequestException("Eşleştirmek için hem optik satırı hem de sınıf listesinden öğrenciyi seçin.");
        var record = await results.MatchRecordAsync(id, recordId,
            new OpticalRecordMatchRequest { StudentNo = studentNo.Trim(), FullName = fullName }, ct);
        TempData.Flash(FlashKind.Success, $"Satır {record.RowNumber}, {record.StudentNo} {record.StudentName} ile eşleştirildi.");
        return Step(id, 3);
    }

    [HttpPost]
    public async Task<IActionResult> Ignore(Guid id, Guid recordId, CancellationToken ct)
    {
        var record = await results.MatchRecordAsync(id, recordId, new OpticalRecordMatchRequest { Ignore = true }, ct);
        TempData.Flash(FlashKind.Success, $"Satır {record.RowNumber} puanlamadan çıkarıldı.");
        return Step(id, 3);
    }

    [HttpPost]
    public async Task<IActionResult> ResetMatch(Guid id, Guid recordId, CancellationToken ct)
    {
        var record = await results.ResetRecordAsync(id, recordId, ct);
        TempData.Flash(FlashKind.Success, record.IsManual
            ? $"{record.RawStudentNo} için ekrandan girilen cevaplar silindi."
            : $"Satır {record.RowNumber} için eşleştirme geri alındı.");
        return Step(id, 3);
    }

    /// <summary>Optikte okunmayan öğrencinin cevapları ekrandan girilir.</summary>
    [HttpPost]
    public async Task<IActionResult> ManualAnswers(Guid id, ManualAnswerRequest request, CancellationToken ct)
    {
        var record = await results.AddManualRecordAsync(id, request, ct);
        TempData.Flash(FlashKind.Success, $"{record.StudentNo} {record.StudentName} için cevaplar girildi ve puanlandı.");
        return Step(id, 3);
    }

    // ---------- 4. adım: not düzenleme ----------

    [HttpPost]
    public async Task<IActionResult> Bonus(Guid id, decimal amount, string? reason, List<Guid>? studentIds, CancellationToken ct)
    {
        var result = await adjustments.AddBonusAsync(id, new BonusRequest { Amount = amount, Reason = reason, StudentIds = studentIds }, ct);
        TempData.Flash(FlashKind.Success, $"{result.AffectedCount} öğrenciye {Ui.N(amount)} puan eklendi.");
        return Step(id, 4);
    }

    [HttpPost]
    [RequestSizeLimit(SheetTable.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> ProjectScores(Guid id, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new BadRequestException("Proje notları dosyası (.xlsx) seçin.");
        var result = await adjustments.ImportProjectScoresAsync(id, file.FileName, await ReadAsync(file, ct), ct);
        TempData.Flash(result.Warnings.Count == 0 ? FlashKind.Success : FlashKind.Info,
            $"{result.AffectedCount} öğrencinin proje puanı eklendi." +
            (result.Warnings.Count > 0 ? "\n" + string.Join("\n", result.Warnings.Take(8)) : ""));
        return Step(id, 4);
    }

    [HttpPost]
    public async Task<IActionResult> ClearAdjustments(Guid id, string? reason, CancellationToken ct)
    {
        await adjustments.ClearAsync(id, null, ct, reason);
        TempData.Flash(FlashKind.Success, "Tüm ek puanlar kaldırıldı.");
        return Step(id, 4);
    }

    /// <summary>Açık uçlu sınavda tablodan değiştirilen ham puanlar (boş: sınava girmedi).</summary>
    [HttpPost]
    public async Task<IActionResult> SaveScores(Guid id, Dictionary<Guid, string>? scores, string? reason, CancellationToken ct)
    {
        var current = (await results.ListAsync(id, ct)).ToDictionary(r => r.StudentId);
        var changed = 0;
        foreach (var (studentId, text) in scores ?? [])
        {
            if (!SheetTable.TryParseScore(text ?? "", out var value))
                throw new BadRequestException($"Geçersiz not: {text}", $"scores[{studentId}]");
            if (current.TryGetValue(studentId, out var r) && r.RawScore == value)
                continue;
            await openEnded.SetScoreAsync(id, studentId, new OpenEndedScoreRequest { RawScore = value, Reason = reason }, ct);
            changed++;
        }
        TempData.Flash(FlashKind.Success, changed == 0 ? "Değişiklik yok." : $"{changed} öğrencinin notu kaydedildi.");
        return Step(id, 4);
    }

    public async Task<IActionResult> ExportScores(Guid id, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        var bytes = excel.ExamScores(exam, await results.ListAsync(id, ct));
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            FileName($"{exam.CourseCode}-{exam.Name}-notlar.xlsx"));
    }

    // ---------- Açık uçlu 3. adım: not yükleme ----------

    [HttpPost]
    [RequestSizeLimit(SheetTable.MaxFileBytes + 64 * 1024)]
    public async Task<IActionResult> UploadScores(Guid id, IFormFile? file, string? reason, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new BadRequestException("Not dosyası (.xlsx) seçin.");
        var result = await openEnded.ImportAsync(id, file.FileName, file.ContentType, await ReadAsync(file, ct), reason, ct);
        TempData.Flash(result.Warnings.Count == 0 ? FlashKind.Success : FlashKind.Info,
            $"{result.GradedCount} öğrencinin notu yüklendi, {result.AbsentCount} öğrenci girmedi." +
            (result.Warnings.Count > 0 ? "\n" + string.Join("\n", result.Warnings.Take(8)) : ""));
        return Step(id, 4);
    }

    // ---------- 5. adım: öğrenme çıktıları ----------

    /// <summary>B, C... kitapçıklarının her sırasındaki sorunun A'daki numarası.</summary>
    [HttpPost]
    public async Task<IActionResult> SaveOrder(Guid id, string booklet, List<int> order, CancellationToken ct)
    {
        var key = (await answerKeys.ListAsync(id, ct)).FirstOrDefault(k => k.Booklet == booklet)
            ?? throw new BadRequestException($"Önce {booklet} kitapçığının cevap anahtarını girin.");
        // Anahtar, kitapçıktaki sıraya göredir (öğrencinin gördüğü 1., 2., ... soru); şıklar yerinde kalır,
        // yalnızca her sıranın A kitapçığındaki karşılığı değişir.
        if (order.Count != key.Answers.Count || order.Distinct().Count() != order.Count || order.Any(q => q < 1 || q > key.Answers.Count))
            throw new BadRequestException("Her hücreye farklı bir soru numarası girilmeli (tüm hücreleri doldurun).");
        await answerKeys.SetAsync(id, booklet, new AnswerKeyRequest { Answers = key.Answers, QuestionOrder = order }, ct);
        TempData.Flash(FlashKind.Success, $"{booklet} kitapçığının soru eşleştirmesi kaydedildi; sonuçlar yeniden hesaplandı.");
        return Step(id, 5);
    }

    /// <summary>Öğrenme çıktısı × soru tablosu. finish=true: sınav tamamlanır ve analiz açılır.</summary>
    [HttpPost]
    public async Task<IActionResult> SaveMatrix(Guid id, List<string>? links, bool finish, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        var matrix = Enumerable.Range(1, exam.QuestionCount).ToDictionary(n => n, _ => new List<Guid>());
        foreach (var link in links ?? [])
            if (link.Split(':') is [var q, var o] && int.TryParse(q, out var n) && Guid.TryParse(o, out var outcomeId) && matrix.ContainsKey(n))
                matrix[n].Add(outcomeId);
        await mapping.SetMatrixAsync(id, matrix, ct);

        if (!finish)
        {
            TempData.Flash(FlashKind.Success, "Öğrenme çıktısı eşleştirmeleri kaydedildi.");
            return Step(id, 5);
        }
        if (matrix.Values.All(v => v.Count == 0))
            throw new BadRequestException("Analiz için en az bir soruyu bir öğrenme çıktısıyla ilişkilendirin.");
        if (exam.Status == nameof(ExamStatus.Draft))
            await exams.CompleteAsync(id, ct);
        TempData.Flash(FlashKind.Success, "Sınav kaydedildi.");
        return RedirectToAction("Report", "Exams", new { id });
    }

    // ---------- Sıfırla ----------

    /// <summary>Adımın verisini temizler (onaylı).</summary>
    [HttpPost]
    public async Task<IActionResult> Reset(Guid id, int step, string? reason, CancellationToken ct)
    {
        var exam = await exams.GetAsync(id, ct);
        var mc = exam.Format == nameof(ExamFormat.MultipleChoice);
        switch (mc ? step : step + 10)
        {
            case 1:
                if (await optical.GetFileAsync(id, ct) is not null) await optical.RemoveAsync(id, ct);
                if ((await classList.GetAsync(id, ct)).Students.Count > 0) await classList.ClearAsync(id, ct);
                break;
            case 2:
                foreach (var key in await answerKeys.ListAsync(id, ct))
                    await answerKeys.DeleteAsync(id, key.Booklet, ct);
                break;
            case 3:
                foreach (var r in (await results.ListRecordsAsync(id, null, ct))
                         .Where(r => !r.IsManual && r.MatchStatus is nameof(MatchStatus.ManuallyMatched) or nameof(MatchStatus.Ignored)))
                    await results.ResetRecordAsync(id, r.Id, ct);
                break;
            case 4:
            case 14:
                await adjustments.ClearAsync(id, null, ct, reason);
                break;
            case 5:
            case 15:
                await mapping.ClearAsync(id, ct);
                break;
            case 11:
                await classList.ClearAsync(id, ct);
                break;
            case 12:
                await exams.UpdateAsync(id, ToRequest(exam, questionCount: 10, maxScore: 100), ct);
                break;
            case 13:
                foreach (var r in (await results.ListAsync(id, ct)).Where(r => r.RawScore is not null))
                    await openEnded.SetScoreAsync(id, r.StudentId, new OpenEndedScoreRequest { Reason = "Sihirbazda adım sıfırlandı" }, ct);
                break;
        }
        TempData.Flash(FlashKind.Success, "Adım sıfırlandı.");
        return Step(id, step);
    }

    // ---------- Yardımcılar ----------

    private RedirectToActionResult Step(Guid id, int step) => RedirectToAction(nameof(Index), new { id, step });

    private async Task<ExamPaperDto?> TryPaperAsync(Guid id, CancellationToken ct)
    {
        try
        {
            return await papers.GetAsync(id, ct);
        }
        catch (NotFoundException)
        {
            return null;
        }
    }

    private static ExamRequest ToRequest(ExamDto e, int? questionCount = null, decimal? maxScore = null, int? bookletCount = null) => new()
    {
        Name = e.Name,
        ExamDate = e.ExamDate,
        Type = Enum.Parse<ExamType>(e.Type),
        Format = Enum.Parse<ExamFormat>(e.Format),
        QuestionCount = questionCount ?? e.QuestionCount,
        MultipleChoiceCount = e.MultipleChoiceCount,
        MaxScore = maxScore ?? e.MaxScore,
        BookletCount = e.Format == nameof(ExamFormat.OpenEnded) ? 1 : Math.Clamp(bookletCount ?? e.BookletCount, 1, 6),
        DistributePointsDynamically = true,
        AllowMultipleCorrectOptions = false,
        OpticalTemplateId = e.OpticalTemplateId
    };

    private static WizardViewModel With(WizardViewModel m,
        OpticalTemplateDto? template = null, AnswerKeyPageViewModel? keys = null, ScoreSummaryDto? summary = null,
        List<ScoreAdjustmentDto>? adjustments = null, Dictionary<Guid, string>? letters = null,
        ExamMappingDto? mapping = null, List<LearningOutcomeDto>? outcomes = null, ExamPaperDto? paper = null) => new()
    {
        Exam = m.Exam, Course = m.Course, Step = m.Step, Steps = m.Steps,
        ClassList = m.ClassList, OpticalFile = m.OpticalFile, Records = m.Records, Results = m.Results,
        Template = template ?? m.Template, Keys = keys ?? m.Keys, Summary = summary ?? m.Summary,
        Adjustments = adjustments ?? m.Adjustments, TermLetters = letters ?? m.TermLetters,
        Mapping = mapping ?? m.Mapping, Outcomes = outcomes ?? m.Outcomes, Paper = paper ?? m.Paper
    };

    private static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    private static string FileName(string name) => string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
}
