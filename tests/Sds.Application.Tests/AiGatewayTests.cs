using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 4.3 "Yapay zekâya gönderilen veriler kimliksizleştirilir, onaysız kişisel veri aktarılmaz; kullanılan model ve
/// sürümü kaydedilir; yapay zekâ notları kendiliğinden değiştirmez."
/// </summary>
public class AiGatewayTests
{
    private readonly TestOrg _org = new();
    private readonly Exam _exam;
    private readonly Student _student;

    /// <summary>PDF'ten çıkarılan metni test belirler (boş = taranmış PDF).</summary>
    private class FixedExtractor(string text) : IDocumentTextExtractor
    {
        public ExtractedDocument Extract(string fileName, byte[] data) =>
            fileName.EndsWith(".pdf") ? new(text, "application/pdf") : new(System.Text.Encoding.UTF8.GetString(data), "text/plain");
    }

    public AiGatewayTests()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _exam = new Exam
        {
            CourseId = course.Id, Name = "Vize", Format = ExamFormat.MultipleChoice, QuestionCount = 2, MaxScore = 100,
            BookletCount = 1, DistributePointsDynamically = true
        };
        _org.Db.Exams.Add(_exam);
        for (var n = 1; n <= 2; n++)
            _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = n, MaxPoints = 50 });
        _org.Db.LearningOutcomes.Add(new LearningOutcome { CourseId = course.Id, Number = 1, Description = "Bir" });
        _student = new Student { StudentNo = "203301099", FullName = "Zeynep Kara" };
        _org.Db.Students.Add(_student);
        _org.Db.ExamStudents.Add(new ExamStudent { ExamId = _exam.Id, StudentId = _student.Id });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
    }

    private ExamPaperService Papers(string pdfText = "") => new(_org.Db, _org.Current, _org.Access, new FixedExtractor(pdfText));
    private AnswerKeyService Keys => new(_org.Db, _org.Access, new GradingService(_org.Db), _org.Current);
    private AnswerKeyParseService Parser(RecordingAi ai, string pdfText = "") => new(_org.Db, _org.Current, _org.Access, Papers(pdfText), ai, Keys);
    private OutcomeMappingService Mapping(RecordingAi ai, string pdfText = "") => new(_org.Db, _org.Current, _org.Access, Papers(pdfText), ai);

    private static readonly string KeyJson = JsonSerializer.Serialize(new
    {
        questions = new[] { 1, 2 }.Select(n => new { number = n, text = $"Soru {n}", options = new[] { "a", "b", "c", "d", "e" }, answer = "A", points = 0 })
    });

    private static readonly string MapJson = JsonSerializer.Serialize(new
    {
        questions = new[] { 1, 2 }.Select(n => new
            { number = n, text = $"Soru {n}", topic = "", outcomes = new[] { new { code = "ÖÇ1", confidence = 0.9, rationale = "r", role = "primary" } } })
    });

    private List<AuditLog> AiLogs() => _org.Db.AuditLogs.AsNoTracking().Where(a => a.Action == AiGateway.AuditAction).OrderBy(a => a.Id).ToList();

    [Fact]
    public async Task Clean_pdf_is_sent_as_document_and_the_call_is_logged()
    {
        await Papers("1. Olasılık nedir? 2. Bayes kuralı").UploadAsync(_exam.Id, "vize.pdf", [1, 2, 3], default);
        var ai = new RecordingAi(KeyJson) { Pdf = true };

        await Parser(ai, "1. Olasılık nedir? 2. Bayes kuralı").ParseAsync(_exam.Id, default);

        Assert.Single(ai.Requests.Single().Documents);
        var log = AiLogs().Single();
        Assert.Equal(_org.CsTeacher.Id, log.UserId);
        Assert.Equal(_exam.Id.ToString(), log.EntityId);
        var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(log.NewValues!)!;
        Assert.Equal(AiFeatures.AnswerKeyParse, values["Ozellik"].GetString());
        Assert.Equal("Fake", values["Saglayici"].GetString());
        Assert.Equal("fake-1", values["Model"].GetString());
        Assert.Equal(0, values["KimliksizlestirilenAlan"].GetInt32());
        Assert.Contains("PDF", values["Gonderim"].GetString());
        Assert.Contains("fake-1", log.Summary);
    }

    [Fact]
    public async Task Pdf_with_personal_data_is_replaced_by_redacted_text()
    {
        const string text = "Ad Soyad: Zeynep Kara  No: 203301099\n1. Olasılık nedir? 2. Bayes kuralı";
        await Papers(text).UploadAsync(_exam.Id, "kagit.pdf", [1, 2, 3], default);
        var ai = new RecordingAi(MapJson) { Pdf = true };

        await Mapping(ai, text).SuggestAsync(_exam.Id, new SuggestMappingRequest(), default);

        var sent = ai.Requests.Single();
        Assert.Empty(sent.Documents); // ham PDF gitmedi
        Assert.Contains("Bayes kuralı", sent.UserPrompt);
        Assert.DoesNotContain("Zeynep", sent.UserPrompt);
        Assert.DoesNotContain("203301099", sent.UserPrompt);
        var log = AiLogs().Single();
        Assert.Contains("kişisel veri bulundu", log.Summary);
        Assert.Contains("2 alan kimliksizleştirildi", log.Summary);
        Assert.Contains(AiFeatures.OutcomeMapping, log.Summary);
    }

    [Fact]
    public async Task Scanned_pdf_needs_explicit_confirmation()
    {
        await Papers().UploadAsync(_exam.Id, "tarama.pdf", [1, 2, 3], default);
        var ai = new RecordingAi(KeyJson, MapJson) { Pdf = true };

        await Assert.ThrowsAsync<AiConfirmationRequiredException>(() => Parser(ai).ParseAsync(_exam.Id, default));
        await Assert.ThrowsAsync<AiConfirmationRequiredException>(() => Mapping(ai).SuggestAsync(_exam.Id, new SuggestMappingRequest(), default));
        Assert.Empty(ai.Requests); // onaysız hiçbir şey gitmedi
        Assert.Empty(AiLogs());

        await Parser(ai).ParseAsync(_exam.Id, confirmScannedDocument: true, default);
        Assert.Single(ai.Requests.Single().Documents);
        Assert.Contains("onayıyla", AiLogs().Single().Summary);

        // PDF desteklemeyen sağlayıcıda taranmış dosya gönderilemez (onay olsa da).
        await Assert.ThrowsAsync<BadRequestException>(() => Parser(new RecordingAi(KeyJson)).ParseAsync(_exam.Id, true, default));
    }

    [Fact]
    public async Task Failed_call_is_logged_too()
    {
        await Papers().SetTextAsync(_exam.Id, new ExamPaperTextRequest { Text = "1. Soru metni 2. Soru metni" }, default);
        var ai = new RecordingAi("{}") { FailWith = "Sağlayıcıya ulaşılamadı" };

        await Assert.ThrowsAsync<ServiceUnavailableException>(() => Parser(ai).ParseAsync(_exam.Id, default));

        var log = AiLogs().Single();
        Assert.Contains("başarısız", log.Summary);
        Assert.Contains("Sağlayıcıya ulaşılamadı", log.NewValues);
    }

    [Fact]
    public async Task Ai_flows_never_change_results_or_keys_without_approval()
    {
        // Kesin anahtar ve puanlanmış sonuç.
        var key = new AnswerKey { ExamId = _exam.Id, Booklet = "A" };
        key.Items.Add(new AnswerKeyItem { Position = 1, CorrectOptions = "B" });
        key.Items.Add(new AnswerKeyItem { Position = 2, CorrectOptions = "C" });
        _org.Db.AnswerKeys.Add(key);
        var questions = _org.Db.ExamQuestions.Where(q => q.ExamId == _exam.Id).OrderBy(q => q.Number).ToList();
        var result = new ExamResult { ExamId = _exam.Id, StudentId = _student.Id, Attendance = AttendanceStatus.Present, RawScore = 50, FinalScore = 50 };
        result.Answers.Add(new ExamAnswer { ExamQuestionId = questions[0].Id, Score = 50, GivenOption = "B" });
        result.Answers.Add(new ExamAnswer { ExamQuestionId = questions[1].Id, Score = 0, GivenOption = "A" });
        _org.Db.ExamResults.Add(result);
        await _org.Db.SaveChangesAsync();
        string Snapshot() => JsonSerializer.Serialize(new
        {
            keys = _org.Db.AnswerKeys.AsNoTracking().Include(k => k.Items).Select(k => new { k.Booklet, items = k.Items.OrderBy(i => i.Position).Select(i => i.CorrectOptions).ToList() }).ToList(),
            results = _org.Db.ExamResults.AsNoTracking().Include(r => r.Answers).Select(r => new { r.RawScore, r.FinalScore, answers = r.Answers.OrderBy(a => a.Score).Select(a => new { a.Score, a.GivenOption }).ToList() }).ToList(),
            points = _org.Db.ExamQuestions.AsNoTracking().Where(q => q.ExamId == _exam.Id).OrderBy(q => q.Number).Select(q => q.MaxPoints).ToList()
        });
        var before = Snapshot();

        await Papers().SetTextAsync(_exam.Id, new ExamPaperTextRequest { Text = "1. Soru metni 2. Soru metni" }, default);
        // Yapay zekâ farklı bir anahtar "buluyor": A, A.
        var draft = await Parser(new RecordingAi(KeyJson)).ParseAsync(_exam.Id, default);
        var mapping = await Mapping(new RecordingAi(MapJson)).SuggestAsync(_exam.Id, new SuggestMappingRequest(), default);
        var analysis = JsonSerializer.Serialize(new
        {
            summary = "Özet", findings = Array.Empty<object>(), recommendations = new[] { "Tekrar" },
            suggestions = new[] { new { action = "ÖÇ1 tekrar edilmeli", rationale = "düşük", outcomeCode = "ÖÇ1", questionNumbers = new[] { 2 }, citedRate = 0m } }
        });
        await new ReportService(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), new RecordingAi(analysis), _org.Rules)
            .GenerateAnalysisAsync(_exam.Id, default);

        Assert.Equal(before, Snapshot()); // anahtar, puanlar, sonuçlar aynı
        Assert.Equal("Draft", draft.Status);
        Assert.All(mapping.Questions.SelectMany(q => q.Outcomes), l => Assert.Equal(nameof(LinkStatus.Suggested), l.Status));
        Assert.All(_org.Db.ImprovementActions.AsNoTracking(), a => Assert.Equal("Proposed", a.Status));
        Assert.Equal(3, AiLogs().Count); // her çağrı kayıtlı
    }
}
