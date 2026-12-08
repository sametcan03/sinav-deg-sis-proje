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

/// <summary>İstekleri kaydeden sahte yapay zekâ: sırayla verilen yanıtları döner.</summary>
public class RecordingAi(params string[] answers) : IAiClient
{
    private int _next;
    public List<AiRequest> Requests { get; } = [];
    public bool IsConfigured => true;
    public string ProviderName => "Fake";
    public bool Pdf { get; init; }
    public bool SupportsPdf => Pdf;
    /// <summary>Doluysa çağrı bu iletiyle başarısız olur (sağlayıcıya ulaşılamadı).</summary>
    public string? FailWith { get; init; }

    public Task<AiResponse> CompleteAsync(AiRequest request, CancellationToken ct)
    {
        Requests.Add(request);
        if (FailWith is not null)
            throw new AiUnavailableException(FailWith);
        return Task.FromResult(new AiResponse(answers[Math.Min(_next++, answers.Length - 1)], "fake-1"));
    }
}

/// <summary>
/// Aşama 4: 4.1 cevap anahtarı ayrıştırma ve düzeltme (kabul 5), 4.2 çok çıktılı soruda puan payı ve çift sayım
/// olmaması (kabul 6), 4.3 yapay zekâya kişisel veri gitmemesi.
/// </summary>
public class AiStageTests
{
    private readonly TestOrg _org = new();
    private readonly Course _course;
    private readonly Exam _exam;

    private class NoExtractor : IDocumentTextExtractor
    {
        public ExtractedDocument Extract(string fileName, byte[] data) => new("", "text/plain");
    }

    public AiStageTests()
    {
        _course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _exam = new Exam
        {
            CourseId = _course.Id, Name = "Vize", Format = ExamFormat.MultipleChoice, QuestionCount = 4, MaxScore = 100,
            BookletCount = 1, DistributePointsDynamically = true
        };
        _org.Db.Exams.Add(_exam);
        for (var n = 1; n <= 4; n++)
            _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = n, MaxPoints = 25 });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
    }

    private ExamPaperService Papers => new(_org.Db, _org.Current, _org.Access, new NoExtractor());
    private AnswerKeyService Keys => new(_org.Db, _org.Access, new GradingService(_org.Db), _org.Current);
    private AnswerKeyParseService Parser(IAiClient ai) => new(_org.Db, _org.Current, _org.Access, Papers, ai, Keys);

    private static string KeyJson(params (int N, string Answer)[] q) => JsonSerializer.Serialize(new
    {
        questions = q.Select(x => new { number = x.N, text = $"Soru {x.N}", options = new[] { "a", "b", "c", "d", "e" }, answer = x.Answer, points = 0 })
    });

    // ---------- 4.1 ----------

    [Fact]
    public async Task Parsed_key_is_a_draft_until_corrected_and_approved()
    {
        await Papers.SetTextAsync(_exam.Id, new ExamPaperTextRequest { Text = "1. ... 2. ... 3. ... 4. ..." }, default);
        // 2. soru yanlış ayrıştırıldı (Z), 3. okunamadı, 4. kağıtta bulunamadı.
        var parser = Parser(new RecordingAi(KeyJson((1, "A"), (2, "Z"), (3, ""))));

        var draft = await parser.ParseAsync(_exam.Id, default);

        Assert.Equal("Draft", draft.Status);
        Assert.Equal(["A", null, null, null], draft.Questions.Select(q => q.Answer));
        Assert.Equal([2, 3, 4], draft.Questions.Where(q => q.Issues.Count > 0).Select(q => q.Number));
        Assert.Contains("Soru metni bulunamadı.", draft.Questions[3].Issues);
        Assert.Single(draft.Warnings);
        Assert.Empty(_org.Db.AnswerKeys); // taslak puanlamayı etkilemez

        var missing = await Assert.ThrowsAsync<BadRequestException>(() => parser.ApproveAsync(_exam.Id, default));
        Assert.Contains("2, 3, 4", missing.Message);

        var edited = await parser.UpdateAsync(_exam.Id, new AnswerKeyDraftRequest
        {
            Questions = [new() { Number = 2, Answer = "c" }, new() { Number = 3, Answer = "D" }, new() { Number = 4, Answer = "E", Text = "Dördüncü soru" }]
        }, default);
        Assert.Equal("Edited", edited.Source);
        Assert.All(edited.Questions, q => Assert.Empty(q.Issues));

        var approved = await parser.ApproveAsync(_exam.Id, default);
        Assert.Equal("Approved", approved.Status);
        var key = await Keys.ListAsync(_exam.Id, default);
        Assert.Equal(["A", "C", "D", "E"], key.Single().Answers);
        Assert.Equal("Dördüncü soru", _org.Db.ExamQuestions.AsNoTracking().Single(q => q.ExamId == _exam.Id && q.Number == 4).Text);
        await Assert.ThrowsAsync<ConflictException>(() => parser.ApproveAsync(_exam.Id, default));

        // Ayrıştırma, düzeltme ve onay ayrı sürümler olarak durur.
        Assert.Equal(3, _org.Db.VersionSnapshots.Count(v => v.Kind == AnswerKeyParseService.DraftKind));
    }

    [Fact]
    public async Task Parse_requires_paper_and_permission()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Parser(new RecordingAi("{}")).ParseAsync(_exam.Id, default));
        _org.As(_org.EeTeacher);
        await Assert.ThrowsAsync<NotFoundException>(() => Parser(new RecordingAi("{}")).ParseAsync(_exam.Id, default));
    }

    // ---------- 4.2 ----------

    [Fact]
    public void Shares_are_equal_by_default_and_follow_weights()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        Assert.Equal(0.5m, OutcomeShares.For([(a, null), (b, null)])[a]);
        Assert.Equal(0.7m, OutcomeShares.For([(a, 70), (b, 30)])[a]);
        Assert.Equal(1m, OutcomeShares.For([(a, null)])[a]);
    }

    [Fact]
    public async Task Multi_outcome_question_points_are_shared_without_double_counting()
    {
        var o1 = new LearningOutcome { CourseId = _course.Id, Number = 1, Description = "Bir" };
        var o2 = new LearningOutcome { CourseId = _course.Id, Number = 2, Description = "İki" };
        _org.Db.LearningOutcomes.AddRange(o1, o2);
        var q = _org.Db.ExamQuestions.Where(x => x.ExamId == _exam.Id).OrderBy(x => x.Number).ToList();
        // S1 → ÖÇ1, S2 → ÖÇ2, S3 → ÖÇ1 (%70, birincil) + ÖÇ2 (%30). S4 eşleştirilmedi.
        _org.Db.QuestionOutcomes.AddRange(
            new QuestionOutcome { ExamQuestionId = q[0].Id, LearningOutcomeId = o1.Id },
            new QuestionOutcome { ExamQuestionId = q[1].Id, LearningOutcomeId = o2.Id });
        await _org.Db.SaveChangesAsync();
        var mapping = new OutcomeMappingService(_org.Db, _org.Current, _org.Access, Papers, new RecordingAi("{}"));
        await Assert.ThrowsAsync<BadRequestException>(() => mapping.SetQuestionOutcomesAsync(_exam.Id, 3,
            new QuestionOutcomesRequest { OutcomeIds = [o1.Id, o2.Id], Weights = new() { [o1.Id] = 70, [o2.Id] = 20 } }, default));
        var dto = await mapping.SetQuestionOutcomesAsync(_exam.Id, 3,
            new QuestionOutcomesRequest { OutcomeIds = [o1.Id, o2.Id], PrimaryOutcomeId = o1.Id, Weights = new() { [o1.Id] = 70, [o2.Id] = 30 } }, default);
        var links = dto.Questions.Single(x => x.Number == 3).Outcomes;
        Assert.Equal([(true, 70m), (false, 30m)], links.Select(l => (l.IsPrimary, l.Share)));

        // Bir öğrenci: S1 tam, S2 0, S3 tam (25), S4 0.
        var s = new Student { StudentNo = "100000001", FullName = "Ali Veli" };
        _org.Db.Students.Add(s);
        var r = new ExamResult { ExamId = _exam.Id, StudentId = s.Id, Attendance = AttendanceStatus.Present, RawScore = 50 };
        r.Answers.Add(new ExamAnswer { ExamQuestionId = q[0].Id, Score = 25, GivenOption = "A" });
        r.Answers.Add(new ExamAnswer { ExamQuestionId = q[1].Id, Score = 0, GivenOption = "B" });
        r.Answers.Add(new ExamAnswer { ExamQuestionId = q[2].Id, Score = 25, GivenOption = "C" });
        r.Answers.Add(new ExamAnswer { ExamQuestionId = q[3].Id, Score = 0, GivenOption = "D" });
        _org.Db.ExamResults.Add(r);
        await _org.Db.SaveChangesAsync();

        var report = await new ReportService(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), new RecordingAi("{}"), _org.Rules)
            .BuildAsync(_exam.Id, default);

        var oc1 = report.Outcomes.Single(o => o.Number == 1);
        var oc2 = report.Outcomes.Single(o => o.Number == 2);
        Assert.Equal(42.5m, oc1.Points);                 // 25 + 0,7 × 25
        Assert.Equal(32.5m, oc2.Points);                 // 25 + 0,3 × 25
        Assert.Equal(100m, oc1.SuccessRate);             // (25 + 17,5) / 42,5
        Assert.Equal(23.1m, oc2.SuccessRate);            // 7,5 / 32,5
        Assert.Equal(75m, report.OutcomeTotals!.MappedPoints);
        Assert.Equal(report.OutcomeTotals.MappedPoints, report.OutcomeTotals.AttributedPoints); // çift sayım yok
        Assert.Equal(66.7m, report.OutcomeTotals.OverallSuccess); // 50 / 75
    }

    // ---------- 4.3 ----------

    [Fact]
    public void Redact_removes_student_numbers_names_emails_and_ids()
    {
        var students = new List<(string, string)> { ("203301017", "Merve Aydın"), ("203301018", "Ali Can Yılmaz") };
        var text = "Kağıt: Merve  Aydın (203301017), ALİ CAN YILMAZ, ali@ogr.edu.tr, TC 12345678901, no 2033010199.";

        var redacted = AiPrivacy.Redact(text, students);

        Assert.False(AiPrivacy.ContainsPersonalData(redacted, students), redacted);
        Assert.Contains(AiPrivacy.NameMask, redacted);
        Assert.Contains(AiPrivacy.StudentNoMask, redacted);
        Assert.Contains(AiPrivacy.EmailMask, redacted);
        Assert.Contains(AiPrivacy.IdMask, redacted);
    }

    [Theory]
    [InlineData("Ad Soyad: Deniz Yıldız  No: 1", "Ad Soyad: [ÖĞRENCİ]  No: 1")]
    [InlineData("ADI SOYADI:Deniz Yıldız\n1. Soru", "ADI SOYADI:[ÖĞRENCİ]\n1. Soru")]
    [InlineData("Öğrenci adı: Deniz", "Öğrenci adı: [ÖĞRENCİ]")]
    [InlineData("İsim: Deniz Yıldız Numara: 5", "İsim: [ÖĞRENCİ] Numara: 5")]
    public void Labeled_name_of_unlisted_student_is_masked(string text, string expected)
    {
        var redacted = AiPrivacy.Redact(text, []);
        Assert.Equal(expected, redacted);
        Assert.True(AiPrivacy.ContainsPersonalData(text, []));
        Assert.False(AiPrivacy.ContainsPersonalData(redacted, []));
    }

    [Theory]
    [InlineData("Adı Soyadı: ............  Numarası: ..........")]
    [InlineData("Adı Soyadı: Numarası:\n1. Olasılık nedir?")]
    public void Blank_exam_header_is_not_personal_data(string text) =>
        Assert.False(AiPrivacy.ContainsPersonalData(text, []), AiPrivacy.Redact(text, []));

    [Fact]
    public async Task Requests_to_ai_carry_no_personal_data()
    {
        var s = new Student { StudentNo = "203301099", FullName = "Zeynep Kara" };
        _org.Db.Students.Add(s);
        _org.Db.ExamStudents.Add(new ExamStudent { ExamId = _exam.Id, StudentId = s.Id });
        await _org.Db.SaveChangesAsync();
        // Öğretim elemanı yanlışlıkla öğrencinin cevap kağıdını yükledi.
        await Papers.SetTextAsync(_exam.Id, new ExamPaperTextRequest { Text = "Ad: Zeynep Kara No: 203301099 zeynep@ogr.edu.tr\n1. Soru" }, default);
        var ai = new RecordingAi(KeyJson((1, "A")));

        await Parser(ai).ParseAsync(_exam.Id, default);

        var sent = ai.Requests.Single();
        var students = await AiPrivacy.StudentsAsync(_org.Db, _exam.Id, default);
        Assert.False(AiPrivacy.ContainsPersonalData(sent.SystemPrompt + sent.UserPrompt, students));
        Assert.DoesNotContain("Zeynep", sent.UserPrompt);
        Assert.DoesNotContain("203301099", sent.UserPrompt);
    }
}
