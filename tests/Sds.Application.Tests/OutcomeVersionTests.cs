using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Outcomes;
using Sds.Core.Entities;

namespace Sds.Application.Tests;

/// <summary>2.3 Öğrenme çıktısı sürümleri: soruya bağlı çıktı değişince yeni sürüm açılır, eski sınav eskisinde kalır.</summary>
public class OutcomeVersionTests
{
    private readonly TestOrg _org = new();

    private class NoExtractor : IDocumentTextExtractor
    {
        public ExtractedDocument Extract(string fileName, byte[] data) => new("", "text/plain");
    }

    private OutcomeService Outcomes => new(_org.Db, _org.Scope, new NoExtractor());

    private (Course Course, LearningOutcome Outcome, ExamQuestion Question) LinkedOutcome()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        var outcome = new LearningOutcome { CourseId = course.Id, Number = 1, Description = "Eski metin" };
        var exam = _org.Exam(course);
        var question = new ExamQuestion { ExamId = exam.Id, Number = 1, MaxPoints = 10 };
        _org.Db.AddRange(outcome, question, new QuestionOutcome { ExamQuestionId = question.Id, LearningOutcomeId = outcome.Id });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
        return (course, outcome, question);
    }

    [Fact]
    public async Task Changing_a_linked_outcome_creates_a_new_version()
    {
        var (course, outcome, _) = LinkedOutcome();

        var updated = await Outcomes.UpdateAsync(course.Id, outcome.Id,
            new LearningOutcomeRequest { Description = "Yeni metin" }, default);

        Assert.NotEqual(outcome.Id, updated.Id);
        Assert.Equal("Yeni metin", updated.Description);
        _org.Db.ChangeTracker.Clear();
        var old = _org.Db.LearningOutcomes.Single(o => o.Id == outcome.Id);
        Assert.Equal("Eski metin", old.Description);
        Assert.Equal(updated.Id, old.ReplacedById);
        Assert.Equal(outcome.Id, _org.Db.QuestionOutcomes.Single().LearningOutcomeId); // eski sınav eski sürümde
    }

    [Fact]
    public async Task Course_lists_only_current_versions()
    {
        var (course, outcome, _) = LinkedOutcome();
        await Outcomes.UpdateAsync(course.Id, outcome.Id, new LearningOutcomeRequest { Description = "Yeni metin" }, default);

        var list = await Outcomes.ListAsync(course.Id, default);

        Assert.Equal(["Yeni metin"], list.Select(o => o.Description));
        Assert.Equal(0, list[0].LinkedQuestionCount);
    }

    [Fact]
    public async Task Unlinked_outcome_is_edited_in_place()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        var outcome = new LearningOutcome { CourseId = course.Id, Number = 1, Description = "Eski" };
        _org.Db.Add(outcome);
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);

        var updated = await Outcomes.UpdateAsync(course.Id, outcome.Id, new LearningOutcomeRequest { Description = "Yeni" }, default);

        Assert.Equal(outcome.Id, updated.Id);
        Assert.Single(_org.Db.LearningOutcomes);
    }

    [Fact]
    public async Task Linked_outcome_number_cannot_change()
    {
        var (course, outcome, _) = LinkedOutcome();

        await Assert.ThrowsAsync<BadRequestException>(() => Outcomes.UpdateAsync(course.Id, outcome.Id,
            new LearningOutcomeRequest { Number = 5, Description = "Eski metin" }, default));
    }

    [Fact]
    public async Task Old_version_cannot_be_edited_again()
    {
        var (course, outcome, _) = LinkedOutcome();
        await Outcomes.UpdateAsync(course.Id, outcome.Id, new LearningOutcomeRequest { Description = "Yeni metin" }, default);

        await Assert.ThrowsAsync<NotFoundException>(() => Outcomes.UpdateAsync(course.Id, outcome.Id,
            new LearningOutcomeRequest { Description = "Başka" }, default));
    }
}
