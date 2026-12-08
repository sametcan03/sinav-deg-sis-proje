using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Improvements;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.Infrastructure.Spreadsheets;
using UglyToad.PdfPig;

namespace Sds.Application.Tests;

/// <summary>
/// Aşama 6: 6.1 iyileştirme önerisi akışı (kabul 8: öneriler sayısal analizle tutarlı; kabul/düzenle/reddet/kendi
/// değerlendirmesi) ve 6.2 indirilen raporların (PDF, Excel) ekrandaki değerlerle aynı olması (kabul 9).
/// </summary>
public class ImprovementTests
{
    private readonly TestOrg _org = new();
    private readonly Exam _exam;

    public ImprovementTests()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _exam = new Exam { CourseId = course.Id, Name = "Vize", Type = ExamType.Midterm, Format = ExamFormat.MultipleChoice, QuestionCount = 4, MaxScore = 100, BookletCount = 1 };
        _org.Db.Exams.Add(_exam);
        var qs = Enumerable.Range(1, 4).Select(n => new ExamQuestion { ExamId = _exam.Id, Number = n, MaxPoints = 25, Topic = n <= 2 ? "Önermeler" : "Sayma" }).ToList();
        _org.Db.ExamQuestions.AddRange(qs);
        var key = new AnswerKey { ExamId = _exam.Id, Booklet = "A" };
        for (var i = 1; i <= 4; i++)
            key.Items.Add(new AnswerKeyItem { AnswerKeyId = key.Id, Position = i, CorrectOptions = "A" });
        _org.Db.AnswerKeys.Add(key);
        var o1 = new LearningOutcome { CourseId = course.Id, Number = 1, Description = "Önermeleri açıklar" };
        var o2 = new LearningOutcome { CourseId = course.Id, Number = 2, Description = "Sayma yapar" };
        _org.Db.LearningOutcomes.AddRange(o1, o2);
        _org.Db.QuestionOutcomes.AddRange(
            new QuestionOutcome { ExamQuestionId = qs[0].Id, LearningOutcomeId = o1.Id },
            new QuestionOutcome { ExamQuestionId = qs[1].Id, LearningOutcomeId = o1.Id },
            new QuestionOutcome { ExamQuestionId = qs[2].Id, LearningOutcomeId = o2.Id },
            new QuestionOutcome { ExamQuestionId = qs[3].Id, LearningOutcomeId = o2.Id });
        // Beş öğrenci; sayma (S3, S4) zayıf.
        string[] sheets = ["AAAA", "AAAB", "AABB", "ABBB", "AAB "];
        for (var s = 0; s < sheets.Length; s++)
        {
            var st = new Student { StudentNo = $"20330200{s}", FullName = $"Öğrenci {s}" };
            _org.Db.Students.Add(st);
            var r = new ExamResult { ExamId = _exam.Id, StudentId = st.Id, Attendance = AttendanceStatus.Present };
            for (var i = 0; i < 4; i++)
            {
                var g = sheets[s][i] == ' ' ? null : sheets[s][i].ToString();
                r.Answers.Add(new ExamAnswer { ExamQuestionId = qs[i].Id, GivenOption = g, Score = g == "A" ? 25 : 0 });
            }
            r.RawScore = r.Answers.Sum(a => a.Score);
            _org.Db.ExamResults.Add(r);
        }
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
    }

    private ReportService Reports(IAiClient? ai = null) =>
        new(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), ai ?? new RecordingAi("{}"), _org.Rules);

    private ImprovementService Improvements => new(_org.Db, _org.Current, _org.Access, Reports());

    private static string AnalysisJson(params object[] suggestions) => JsonSerializer.Serialize(new
    {
        summary = "Özet", findings = Array.Empty<object>(), recommendations = new[] { "Öneri" }, suggestions
    });

    // ---------- 6.1 ----------

    [Fact]
    public async Task Ai_suggestions_are_verified_against_statistics()
    {
        var report = await Reports().BuildAsync(_exam.Id, default);
        var oc2 = report.Outcomes.Single(o => o.Code == "ÖÇ2").SuccessRate!.Value; // 30
        Assert.Equal(30m, oc2);

        Assert.True(ImprovementService.Verify(report, new AiSuggestion("Sayma tekrar", "", "ÖÇ2", [3, 4], 30)).Consistent);
        Assert.True(ImprovementService.Verify(report, new AiSuggestion("Sayma tekrar", "", "ÖÇ2", [3], 30.8m)).Consistent); // ±1
        var wrongRate = ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [3], 50));
        Assert.False(wrongRate.Consistent);
        Assert.Contains("ölçülen %30", wrongRate.Note);
        Assert.False(ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [1], 30)).Consistent); // S1 ÖÇ2'ye bağlı değil
        Assert.False(ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ9", [], null)).Consistent);
        Assert.False(ImprovementService.Verify(report, new AiSuggestion("x", "", null, [], null)).Consistent); // dayanaksız
        var byQuestion = ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [4], 20, RateKinds.QuestionCorrect));
        Assert.True(byQuestion.Consistent);
        Assert.Equal(20m, byQuestion.Actual); // S4 doğru oranı
    }

    [Fact]
    public async Task Rate_kinds_from_the_directive_are_verified()
    {
        var report = await Reports().BuildAsync(_exam.Id, default);
        // S3: A A B B B → B şıkkını seçenler %60 ("aynı yanlış seçeneği işaretleyen öğrenci oranı yüksek soru").
        var option = ImprovementService.Verify(report, new AiSuggestion("Çeldirici B ele alınmalı", "", "ÖÇ2", [3], 60, RateKinds.WrongOption, "b"));
        Assert.Equal((true, 60m), (option.Consistent, option.Actual));
        var otherOption = ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [3], 60, RateKinds.WrongOption, "C"));
        Assert.False(otherOption.Consistent); // C seçen yok
        Assert.False(ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [3], 60, RateKinds.WrongOption)).Consistent); // şık yok

        // "Başarısı düşük konu": Sayma (S3, S4) %30.
        var topic = ImprovementService.Verify(report, new AiSuggestion("Sayma tekrar", "", "ÖÇ2", [3, 4], 30, RateKinds.TopicSuccess, Topic: "sayma"));
        Assert.Equal((true, 30m), (topic.Consistent, topic.Actual));
        var topicWrongQ = ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ1", [1], 30, RateKinds.TopicSuccess, Topic: "Sayma"));
        Assert.Contains("1. soru Sayma konusunda değil", topicWrongQ.Note);
        Assert.False(ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [3], 30, RateKinds.TopicSuccess, Topic: "Olasılık")).Consistent);

        // Boş bırakma ve yanlış oranı: S4 boş %20, yanlış %60.
        Assert.True(ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [4], 20, RateKinds.QuestionBlank)).Consistent);
        Assert.True(ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [4], 60, RateKinds.QuestionWrong)).Consistent);
        // Çıktı başarısı yerine soru oranı yazılmışsa tür sayesinde yanlışlıkla "tutarsız" denmez; tür yanlışsa yakalanır.
        Assert.False(ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [4], 60, RateKinds.OutcomeSuccess)).Consistent);
        // ÖÇ2 öğrenci başarıları 100, 50, 0, 0, 0 → eşiğin altında %60.
        var below = ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [3], 60, RateKinds.BelowThreshold));
        Assert.Equal((true, 60m), (below.Consistent, below.Actual));
        Assert.Contains("tanınmadı", ImprovementService.Verify(report, new AiSuggestion("x", "", "ÖÇ2", [3], 40, "guess")).Note);
    }

    [Fact]
    public async Task Suggestion_without_question_rate_or_outcome_is_flagged()
    {
        var report = await Reports().BuildAsync(_exam.Id, default);
        var noQuestion = ImprovementService.Verify(report, new AiSuggestion("Genel tekrar", "", "ÖÇ2", [], 30));
        Assert.False(noQuestion.Consistent);
        Assert.Contains("Gerekçe eksik: ilgili soru belirtilmemiş", noQuestion.Note);
        var noRate = ImprovementService.Verify(report, new AiSuggestion("Sayma tekrar", "", "ÖÇ2", [3], null));
        Assert.Contains("Gerekçe eksik: oran belirtilmemiş", noRate.Note);
        var noOutcome = ImprovementService.Verify(report, new AiSuggestion("S4 gözden geçirilmeli", "", null, [4], 20));
        Assert.False(noOutcome.Consistent);
        Assert.Contains("çıktı (ÖÇ2)", noOutcome.Note);
        // Öğretim elemanının kendi değerlendirmesinde gerekçe zorunlu değildir.
        Assert.True(ImprovementService.Verify(report, new AiSuggestion("Not", "", null, [4], null), requireJustification: false).Consistent);

        // Gerekçesi eksik yapay zekâ önerisi olduğu gibi kabul edilemez; dayanak ekranda tür adıyla gösterilir.
        var ai = new RecordingAi(AnalysisJson(
            new { action = "Genel tekrar yapılmalı", rationale = "", outcomeCode = "ÖÇ2", questionNumbers = Array.Empty<int>(), rateKind = "outcomeSuccess", citedRate = (decimal?)null, option = "", topic = "" },
            new { action = "3. sorudaki B çeldiricisi ele alınmalı", rationale = "", outcomeCode = "ÖÇ2", questionNumbers = new[] { 3 }, rateKind = "wrongOption", citedRate = (decimal?)60, option = "B", topic = "" }));
        await Reports(ai).GenerateAnalysisAsync(_exam.Id, default);
        var list = await Improvements.ListAsync(_exam.Id, default);
        Assert.False(list[0].Consistent);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Improvements.DecideAsync(_exam.Id, list[0].Id, new ImprovementDecisionRequest { Decision = "Accept" }, default));
        Assert.Equal((true, "wrongOption", "B", 60m), (list[1].Consistent, list[1].RateKind, list[1].RateDetail, list[1].BaselineRate!.Value));
        Assert.Equal("3. soruda B şıkkını seçen öğrenci", list[1].RateBasis);
        Assert.Contains("rateKind", ai.Requests.Single().JsonSchema);
    }

    [Fact]
    public async Task Teacher_accepts_edits_rejects_and_writes_own_evaluation()
    {
        var ai = new RecordingAi(AnalysisJson(
            new { action = "Sayma konusu tekrar edilmeli", rationale = "ÖÇ2 %30", outcomeCode = "ÖÇ2", questionNumbers = new[] { 3, 4 }, citedRate = 30 },
            new { action = "Sayma için ek ödev", rationale = "", outcomeCode = "ÖÇ2", questionNumbers = new[] { 3 }, citedRate = 70 },
            new { action = "S4 gözden geçirilmeli", rationale = "", outcomeCode = "ÖÇ2", questionNumbers = new[] { 4 }, rateKind = "questionCorrect", citedRate = 20 }));
        await Reports(ai).GenerateAnalysisAsync(_exam.Id, default);

        var list = await Improvements.ListAsync(_exam.Id, default);
        Assert.Equal(3, list.Count);
        Assert.All(list, a => Assert.Equal("Proposed", a.Status));
        Assert.Equal([true, false, true], list.Select(a => a.Consistent));
        Assert.Equal(30m, list[0].BaselineRate);

        await Improvements.DecideAsync(_exam.Id, list[0].Id, new ImprovementDecisionRequest { Decision = "Accept", Note = "Haftaya tekrar" }, default);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Improvements.DecideAsync(_exam.Id, list[1].Id, new ImprovementDecisionRequest { Decision = "Accept" }, default));
        var edited = await Improvements.DecideAsync(_exam.Id, list[1].Id,
            new ImprovementDecisionRequest { Decision = "Edit", Text = "Sayma için iki ek uygulama dersi" }, default);
        Assert.Equal(("Edited", "Sayma için ek ödev"), (edited.Status, edited.OriginalText));
        var rejected = await Improvements.DecideAsync(_exam.Id, list[2].Id, new ImprovementDecisionRequest { Decision = "Reject" }, default);
        Assert.Equal("Rejected", rejected.Status);
        Assert.NotNull(rejected.DecidedBy);

        var own = await Improvements.AddOwnAsync(_exam.Id, new OwnEvaluationRequest
            { Text = "Önermelerde başarı yeterli", OutcomeNumber = 1, QuestionNumbers = [1, 2] }, default);
        Assert.Equal(("Instructor", "Own", 90m), (own.Source, own.Status, own.BaselineRate!.Value));
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Improvements.AddOwnAsync(_exam.Id, new OwnEvaluationRequest { Text = "Olmayan çıktı", OutcomeNumber = 7 }, default));

        // Yeni yorum üretmek karara bağlanmış önerileri silmez.
        await Reports(new RecordingAi(AnalysisJson())).GenerateAnalysisAsync(_exam.Id, default);
        Assert.Equal(4, (await Improvements.ListAsync(_exam.Id, default)).Count);

        _org.As(_org.EeTeacher);
        await Assert.ThrowsAsync<NotFoundException>(() => Improvements.ListAsync(_exam.Id, default));
    }

    // ---------- 6.2 ----------

    private static string N(decimal v) => v.ToString("0.##", CultureInfo.GetCultureInfo("tr-TR"));

    [Fact]
    public async Task Excel_form_matches_screen_values()
    {
        var reports = Reports();
        var report = await reports.BuildAsync(_exam.Id, default);
        var sheet = await reports.BuildScoreSheetAsync(_exam.Id, default);
        var bytes = new ClosedXmlExcelExporter().ExamAnalysis(new ExcelFormHeader("Test Üniversitesi"), report, sheet);

        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var cells = wb.Worksheets.SelectMany(ws => ws.CellsUsed()).ToList();
        var numbers = cells.Where(c => c.DataType == XLDataType.Number).Select(c => decimal.Round((decimal)c.GetDouble(), 2)).ToHashSet();
        var texts = string.Join(" | ", cells.Select(c => c.GetFormattedString()));

        Assert.True(Has(report.Summary.Mean), $"ortalama {report.Summary.Mean}");
        Assert.True(Has(report.Summary.StdDev), $"std {report.Summary.StdDev}");
        foreach (var o in report.Outcomes)
            Assert.True(Has(o.SuccessRate!.Value) || Has(o.SuccessRate.Value / 100), $"{o.Code} {o.SuccessRate}");
        foreach (var q in report.Questions)
            Assert.True(Has(q.CorrectRate) || Has(q.CorrectRate / 100), $"S{q.Number} {q.CorrectRate}");
        foreach (var s in sheet.Students)
            Assert.Contains(s.StudentNo, texts);
        return;

        bool Has(decimal v) => numbers.Contains(decimal.Round(v, 2)) || texts.Contains(N(v));
    }

    [Fact]
    public async Task Pdf_report_matches_screen_values()
    {
        var report = await Reports().BuildAsync(_exam.Id, default);
        var rendererType = typeof(ClosedXmlExcelExporter).Assembly.GetType("Sds.Infrastructure.Reports.QuestPdfReportRenderer")!;
        var renderer = (IReportPdfRenderer)Activator.CreateInstance(rendererType, nonPublic: true)!;

        using var pdf = PdfDocument.Open(renderer.Render(report));
        var text = string.Join(" ", pdf.GetPages().Select(p => p.Text));

        Assert.Contains(N(report.Summary.Mean), text);
        Assert.Contains(N(report.Summary.Median), text);
        Assert.Contains($"%{N(report.Summary.SuccessRate)}", text);
        foreach (var o in report.Outcomes)
            Assert.Contains($"%{N(o.SuccessRate!.Value)}", text);
        foreach (var q in report.Questions)
            Assert.Contains($"%{N(q.CorrectRate)}", text);
        Assert.Contains($"Güvenirlik ({report.Reliability!.Method})", text);
        Assert.Contains(N(report.Reliability.Coefficient!.Value), text);
        Assert.Contains($"Genel çıktı başarısı %{N(report.OutcomeTotals!.OverallSuccess!.Value)}", text);
        Assert.DoesNotContain("203302000", text); // toplu rapor: öğrenci kimliği yok
    }
}
