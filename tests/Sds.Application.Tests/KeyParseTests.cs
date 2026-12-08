using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 4.1 Yönerge maddesi: yapay zekâ numara, metin, seçenek, cevap ve puanı ayrıştırır; görsel, denklem, kod ve tablolar
/// mümkün olduğunca korunur; okunamayan kısımlar uydurulmaz, bildirilir; anahtar onaysız kesinleşmez (kabul 5);
/// kullanılan model kaydedilir.
/// </summary>
public class KeyParseTests
{
    private readonly TestOrg _org = new();
    private readonly Exam _exam;

    private class NoExtractor : IDocumentTextExtractor
    {
        public ExtractedDocument Extract(string fileName, byte[] data) => new("", "text/plain");
    }

    public KeyParseTests()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _exam = new Exam
        {
            CourseId = course.Id, Name = "Vize", Format = ExamFormat.MultipleChoice, QuestionCount = 3, MaxScore = 30,
            BookletCount = 1, DistributePointsDynamically = false, CreatedByUserId = _org.CsTeacher.Id
        };
        _org.Db.Exams.Add(_exam);
        for (var n = 1; n <= 3; n++)
            _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = n, MaxPoints = 10 });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
    }

    private ExamPaperService Papers => new(_org.Db, _org.Current, _org.Access, new NoExtractor());
    private AnswerKeyService Keys => new(_org.Db, _org.Access, new GradingService(_org.Db), _org.Current);
    private AnswerKeyParseService Parser(string json) => new(_org.Db, _org.Current, _org.Access, Papers, new RecordingAi(json), Keys);

    private static string Json(params object[] q) => JsonSerializer.Serialize(new { questions = q });
    private static object Q(int n, string text, string answer, decimal points, string[]? media = null, string[]? options = null) =>
        new { number = n, text, options = options ?? new[] { "a", "b", "c", "d", "e" }, answer, points, media = media ?? [] };

    private async Task PaperAsync() =>
        await Papers.SetTextAsync(_exam.Id, new ExamPaperTextRequest { Text = "1. ... 2. ... 3. ..." }, default);

    [Fact]
    public async Task Special_content_is_kept_hallucinated_numbers_dropped_and_model_recorded()
    {
        await PaperAsync();
        var parser = Parser(Json(
            Q(1, "$\\int_0^1 x\\,dx$ kaçtır?", "B", 10, ["Denklem"]),
            Q(2, "Çıktı nedir?\n```c\nprintf(\"%d\", 2+3);\n```", "E", 10, ["Kod"]),
            Q(3, "[Görsel: üçgen ABC] Tabloya göre\n| x | y |\n|---|---|\n| 1 | 2 |", "C", 10, ["Görsel", "Tablo"]),
            Q(7, "Uydurma", "A", 10),
            Q(2, "Tekrar", "A", 10)));

        var d = await parser.ParseAsync(_exam.Id, default);

        Assert.Equal("Fake:fake-1", d.Model);
        Assert.Contains("$\\int_0^1", d.Questions[0].Text);
        Assert.Contains("```c", d.Questions[1].Text);
        Assert.Equal(["Denklem"], d.Questions[0].Media);
        Assert.Equal(["Görsel", "Tablo"], d.Questions[2].Media);
        Assert.Contains(d.Questions[2].Issues, i => i.Contains("görsel")); // kâğıtla karşılaştırılmalı
        Assert.Equal(3, d.Questions.Count);
        Assert.Equal("E", d.Questions[1].Answer);                          // tekrar eden 2'nin ilki alındı
        Assert.Contains(d.Warnings, w => w.Contains("olmayan soru numaraları") && w.Contains("7"));
        Assert.Contains(d.Warnings, w => w.Contains("birden çok kez") && w.Contains("2"));
        Assert.Empty(_org.Db.AnswerKeys);                                  // onaysız kesinleşmez
    }

    [Fact]
    public async Task Wrongly_parsed_options_answers_and_points_are_corrected_then_approved()
    {
        await PaperAsync();
        var parser = Parser(Json(Q(1, "Bir", "A", 10, options: ["a", "b"]), Q(2, "İki", "Z", 0), Q(3, "Üç", "", 25)));

        var d = await parser.ParseAsync(_exam.Id, default);
        Assert.Equal([1, 2, 3], d.Questions.Where(q => q.Issues.Count > 0).Select(q => q.Number)); // 2 şık, Z/puan, boş
        await Assert.ThrowsAsync<BadRequestException>(() => parser.ApproveAsync(_exam.Id, default));

        await parser.UpdateAsync(_exam.Id, new AnswerKeyDraftRequest
        {
            Questions =
            [
                new() { Number = 1, Answer = "A", Options = ["a", "b", "c", "d", "e"] },
                new() { Number = 2, Answer = "C", Points = 10 },
                new() { Number = 3, Answer = "D" }
            ]
        }, default);
        // Sabit puanlı sınav: 10 + 10 + 25 = 45 ≠ 30.
        var total = await Assert.ThrowsAsync<BadRequestException>(() => parser.ApproveAsync(_exam.Id, default));
        Assert.Contains("45", total.Message);
        var fixedDraft = await parser.UpdateAsync(_exam.Id, new AnswerKeyDraftRequest { Questions = [new() { Number = 3, Answer = "D", Points = 10 }] }, default);
        Assert.Equal(5, fixedDraft.Questions[0].Options.Count);
        Assert.Equal("Fake:fake-1", fixedDraft.Model);                     // düzeltmede model bilgisi korunur

        var approved = await parser.ApproveAsync(_exam.Id, default);
        Assert.Equal(("Approved", 1), (approved.Status, approved.KeyVersion!.Value));
        Assert.Equal(["A", "C", "D"], (await Keys.ListAsync(_exam.Id, default)).Single().Answers);
    }

    [Fact]
    public async Task Stale_draft_cannot_be_approved_after_question_count_changes()
    {
        await PaperAsync();
        var parser = Parser(Json(Q(1, "Bir", "A", 10), Q(2, "İki", "B", 10), Q(3, "Üç", "C", 10)));
        await parser.ParseAsync(_exam.Id, default);

        _exam.QuestionCount = 4;
        _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = 4, MaxPoints = 0 });
        await _org.Db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<ConflictException>(() => parser.ApproveAsync(_exam.Id, default));
        Assert.Contains("yeniden ayrıştırın", ex.Message);
        Assert.Empty(_org.Db.AnswerKeys);
    }
}
