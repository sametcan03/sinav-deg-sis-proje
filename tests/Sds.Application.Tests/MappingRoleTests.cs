using System.Text.Json;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Mapping;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 4.2 Yapay zekâ soru–çıktı eşleştirmesinde birincil/ikincil ilişki ve gerekçe önerir; öğretim elemanı öneriyi
/// tek tek kabul eder, düzenler veya siler; çok çıktılı soruda puan dağılımı açık kalır.
/// </summary>
public class MappingRoleTests
{
    private readonly TestOrg _org = new();
    private readonly Exam _exam;
    private readonly LearningOutcome _o1, _o2, _o3;

    private class NoExtractor : IDocumentTextExtractor
    {
        public ExtractedDocument Extract(string fileName, byte[] data) => new("", "text/plain");
    }

    public MappingRoleTests()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _exam = new Exam
        {
            CourseId = course.Id, Name = "Vize", Format = ExamFormat.MultipleChoice, QuestionCount = 3, MaxScore = 90, BookletCount = 1
        };
        _org.Db.Exams.Add(_exam);
        for (var n = 1; n <= 3; n++)
            _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = n, MaxPoints = 30 });
        _o1 = new LearningOutcome { CourseId = course.Id, Number = 1, Description = "Bir" };
        _o2 = new LearningOutcome { CourseId = course.Id, Number = 2, Description = "İki" };
        _o3 = new LearningOutcome { CourseId = course.Id, Number = 3, Description = "Üç" };
        _org.Db.LearningOutcomes.AddRange(_o1, _o2, _o3);
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
    }

    private ExamPaperService Papers => new(_org.Db, _org.Current, _org.Access, new NoExtractor());
    private OutcomeMappingService Mapping(params string[] answers) => new(_org.Db, _org.Current, _org.Access, Papers, new RecordingAi(answers));

    private static object O(string code, double confidence, string role) =>
        new { code, confidence, role, rationale = $"{code} gerekçesi" };

    /// <summary>S1 → ÖÇ2 birincil (güveni düşük), ÖÇ3 ikincil (güveni yüksek); S2 iki "birincil"; S3 rol yok.</summary>
    private static string Answer() => JsonSerializer.Serialize(new
    {
        questions = new object[]
        {
            new { number = 1, text = "S1", topic = "", outcomes = new[] { O("ÖÇ2", 0.7, "primary"), O("ÖÇ3", 0.95, "secondary") } },
            new { number = 2, text = "S2", topic = "", outcomes = new[] { O("ÖÇ1", 0.6, "primary"), O("ÖÇ2", 0.8, "primary") } },
            new { number = 3, text = "S3", topic = "", outcomes = new[] { new { code = "ÖÇ1", confidence = 0.9, rationale = "eski biçim" } } }
        }
    });

    private static string Roles(ExamMappingDto m, int n) => string.Join(",", m.Questions.Single(q => q.Number == n).Outcomes
        .Where(l => l.Status != nameof(LinkStatus.Rejected)).OrderBy(l => l.OutcomeNumber)
        .Select(l => $"{l.Code}:{(l.IsPrimary ? "B" : "İ")}"));

    [Fact]
    public async Task Ai_suggests_primary_and_secondary_with_rationale()
    {
        await Papers.SetTextAsync(_exam.Id, new ExamPaperTextRequest { Text = "1. Soru 2. Soru 3. Soru" }, default);
        var ai = new RecordingAi(Answer());
        var m = await new OutcomeMappingService(_org.Db, _org.Current, _org.Access, Papers, ai)
            .SuggestAsync(_exam.Id, new SuggestMappingRequest(), default);

        Assert.Equal("ÖÇ2:B,ÖÇ3:İ", Roles(m, 1)); // güven değil yapay zekânın rolü
        Assert.Equal("ÖÇ1:İ,ÖÇ2:B", Roles(m, 2)); // iki birincil: güveni yüksek olan
        Assert.Equal("ÖÇ1:B", Roles(m, 3));       // rol yoksa en güvenli
        Assert.Equal("ÖÇ3 gerekçesi", m.Questions[0].Outcomes.Single(l => l.Code == "ÖÇ3").Rationale);
        Assert.Equal(50, m.Questions[0].Outcomes.Single(l => l.Code == "ÖÇ3").Share); // pay eşit, açık
        // İstem ve şema rolü istiyor.
        Assert.Contains("primary", ai.Requests[0].SystemPrompt + ai.Requests[0].UserPrompt);
        Assert.Contains("\"role\"", ai.Requests[0].JsonSchema);
    }

    [Fact]
    public async Task Single_suggestion_can_be_accepted_or_deleted()
    {
        await Papers.SetTextAsync(_exam.Id, new ExamPaperTextRequest { Text = "1. Soru 2. Soru 3. Soru" }, default);
        var mapping = Mapping(Answer(), Answer());
        await mapping.SuggestAsync(_exam.Id, new SuggestMappingRequest(), default);

        var m = await mapping.DecideSuggestionAsync(_exam.Id, 1, _o3.Id, accept: true, default);
        var s1 = m.Questions[0].Outcomes;
        Assert.Equal(nameof(LinkStatus.Approved), s1.Single(l => l.Code == "ÖÇ3").Status);
        Assert.Equal(nameof(LinkStatus.Suggested), s1.Single(l => l.Code == "ÖÇ2").Status); // diğeri onay bekliyor
        Assert.False(s1.Single(l => l.Code == "ÖÇ3").IsPrimary); // kabul rolü değiştirmez

        // Birincil öneri silinirse kalan çıktı birincil olur ve puanın tamamını alır.
        m = await mapping.DecideSuggestionAsync(_exam.Id, 1, _o2.Id, accept: false, default);
        Assert.Equal("ÖÇ3:B", Roles(m, 1));
        Assert.Equal(100, m.Questions[0].Outcomes.Single(l => l.Code == "ÖÇ3").Share);
        Assert.Equal(nameof(LinkStatus.Rejected), m.Questions[0].Outcomes.Single(l => l.Code == "ÖÇ2").Status);

        // Silinen öneri yeniden önerilmez; onaylı korunur.
        m = await mapping.SuggestAsync(_exam.Id, new SuggestMappingRequest(), default);
        Assert.Equal("ÖÇ3:B", Roles(m, 1));

        await Assert.ThrowsAsync<NotFoundException>(() => mapping.DecideSuggestionAsync(_exam.Id, 3, _o3.Id, true, default));
        _org.As(_org.EeTeacher);
        await Assert.ThrowsAsync<NotFoundException>(() => mapping.DecideSuggestionAsync(_exam.Id, 1, _o3.Id, true, default));
    }

    [Fact]
    public async Task Teacher_primary_and_shares_survive_resuggest_but_not_a_changed_outcome_set()
    {
        await Papers.SetTextAsync(_exam.Id, new ExamPaperTextRequest { Text = "1. Soru 2. Soru 3. Soru" }, default);
        var mapping = Mapping(Answer(), Answer());
        await mapping.SuggestAsync(_exam.Id, new SuggestMappingRequest(), default);

        // Öğretim elemanı düzenler: S1'de ÖÇ3 birincil, %70/%30.
        await mapping.SetQuestionOutcomesAsync(_exam.Id, 1, new QuestionOutcomesRequest
        {
            OutcomeIds = [_o2.Id, _o3.Id], PrimaryOutcomeId = _o3.Id, Weights = new() { [_o2.Id] = 30, [_o3.Id] = 70 }
        }, default);
        var m = await mapping.SuggestAsync(_exam.Id, new SuggestMappingRequest(), default);
        Assert.Equal("ÖÇ2:İ,ÖÇ3:B", Roles(m, 1)); // yeniden öneri öğretim elemanının birincilini ezmez
        Assert.Equal(70, m.Questions[0].Outcomes.Single(l => l.Code == "ÖÇ3").Share);

        // Tablo üzerinden S1'in çıktı kümesi değişince eski paylar geçersiz: eşit bölünür, birincil kalır.
        m = await mapping.SetMatrixAsync(_exam.Id, new() { [1] = [_o1.Id, _o3.Id], [2] = [_o1.Id, _o2.Id], [3] = [_o1.Id] }, default);
        Assert.Equal("ÖÇ1:İ,ÖÇ3:B", Roles(m, 1));
        Assert.All(m.Questions[0].Outcomes.Where(l => l.Status != nameof(LinkStatus.Rejected)), l => Assert.Equal(50, l.Share));
        Assert.All(m.Questions, q => Assert.Single(q.Outcomes, l => l.IsPrimary && l.Status != nameof(LinkStatus.Rejected)));

        // Elle kayıt birincil belirtmezse mevcut birincil korunur.
        m = await mapping.SetQuestionOutcomesAsync(_exam.Id, 1, new QuestionOutcomesRequest { OutcomeIds = [_o1.Id, _o3.Id] }, default);
        Assert.Equal("ÖÇ1:İ,ÖÇ3:B", Roles(m, 1));
    }
}
