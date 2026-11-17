using Microsoft.EntityFrameworkCore;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;

namespace Sds.Application.Tests;

/// <summary>Optik kayıtların puanlanması; veritabanı yerine bellek içi EF Core sağlayıcısı kullanılır.</summary>
public class GradingServiceTests
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);

    private readonly Exam _exam;

    public GradingServiceTests()
    {
        var course = new Course { Code = "BM101", Name = "Test" };
        _exam = new Exam { CourseId = course.Id, Name = "Vize", MaxScore = 100, QuestionCount = 4, BookletCount = 1 };
        _db.Courses.Add(course);
        _db.Exams.Add(_exam);
    }

    private void Questions(params decimal[] points)
    {
        for (var i = 0; i < points.Length; i++)
            _db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = i + 1, MaxPoints = points[i] });
        _exam.QuestionCount = points.Length;
    }

    private void Key(string booklet, string[] correct, int[]? order = null)
    {
        var key = new AnswerKey { ExamId = _exam.Id, Booklet = booklet };
        for (var i = 0; i < correct.Length; i++)
            key.Items.Add(new AnswerKeyItem { AnswerKeyId = key.Id, Position = i + 1, CorrectOptions = correct[i] });
        _db.AnswerKeys.Add(key);
        if (order is null)
            return;
        for (var i = 0; i < order.Length; i++)
            _db.BookletQuestionMaps.Add(new BookletQuestionMap
                { ExamId = _exam.Id, Booklet = booklet, Position = i + 1, QuestionNumber = order[i] });
    }

    private Student Sheet(string? booklet, string answers, MatchStatus status = MatchStatus.AutoMatched, bool onRoster = true)
    {
        var student = new Student { StudentNo = Guid.NewGuid().ToString("N")[..9], FullName = "Öğrenci" };
        _db.Students.Add(student);
        _db.OpticalRecords.Add(new OpticalRecord
        {
            ExamId = _exam.Id, RowNumber = _db.ChangeTracker.Entries<OpticalRecord>().Count() + 1,
            Booklet = booklet, RawAnswers = answers, MatchStatus = status, SuggestedStudentId = student.Id
        });
        if (onRoster)
            _db.ExamStudents.Add(new ExamStudent { ExamId = _exam.Id, StudentId = student.Id });
        return student;
    }

    private Student AbsentOnRoster()
    {
        var student = new Student { StudentNo = "000000001", FullName = "Gelmeyen" };
        _db.Students.Add(student);
        _db.ExamStudents.Add(new ExamStudent { ExamId = _exam.Id, StudentId = student.Id });
        return student;
    }

    private async Task<GradingSummaryDto> GradeAsync()
    {
        await _db.SaveChangesAsync();
        return await new GradingService(_db).GradeAsync(_exam, CancellationToken.None);
    }

    private ExamResult ResultOf(Student s) =>
        _db.ExamResults.Include(r => r.Answers).ThenInclude(a => a.ExamQuestion).Single(r => r.StudentId == s.Id);

    [Fact]
    public async Task Correct_answers_earn_equal_shares_of_max_score()
    {
        Questions(0, 0, 0, 0);
        Key("A", ["A", "B", "C", "D"]);
        var all = Sheet("A", "ABCD");
        var half = Sheet("A", "AB-E");

        await GradeAsync();

        Assert.Equal(100m, ResultOf(all).RawScore);
        Assert.Equal(50m, ResultOf(half).RawScore);
    }

    [Fact]
    public async Task Booklet_B_is_scored_against_its_own_order_and_saved_by_question_number()
    {
        Questions(0, 0, 0, 0);
        _exam.BookletCount = 2;
        Key("A", ["A", "B", "C", "D"]);
        // B kitapçığının 1. sırası asıl 3. soru, 2. sırası 1. soru... Şıklar yerinde kalır.
        Key("B", ["C", "A", "D", "B"], [3, 1, 4, 2]);
        var a = Sheet("A", "ABCD");
        var b = Sheet("B", "CADB");
        var bWithAKey = Sheet("B", "ABCD");

        await GradeAsync();

        Assert.Equal(100m, ResultOf(a).RawScore);
        Assert.Equal(100m, ResultOf(b).RawScore);
        Assert.Equal(0m, ResultOf(bWithAKey).RawScore);
        var answers = ResultOf(b).Answers.ToDictionary(x => x.ExamQuestion.Number, x => x.GivenOption);
        Assert.Equal("A", answers[1]);
        Assert.Equal("C", answers[3]);
        Assert.Equal("B", ResultOf(b).Booklet);
    }

    [Fact]
    public async Task Blank_multiple_and_invalid_marks_score_zero()
    {
        Questions(0, 0, 0, 0);
        Key("A", ["A", "B", "C", "D"]);
        var s = Sheet("A", "A-*?");

        await GradeAsync();

        var r = ResultOf(s);
        Assert.Equal(25m, r.RawScore);
        var given = r.Answers.ToDictionary(x => x.ExamQuestion.Number, x => x.GivenOption);
        Assert.Null(given[2]);
        Assert.Equal(GradingService.MultipleMark, given[3]);
        Assert.Equal(GradingService.InvalidMark, given[4]);
    }

    [Fact]
    public async Task Any_of_multiple_correct_options_is_accepted()
    {
        Questions(0, 0);
        Key("A", ["AB", "C"]);
        var first = Sheet("A", "AC");
        var second = Sheet("A", "BC");
        var both = Sheet("A", "*C");

        await GradeAsync();

        Assert.Equal(100m, ResultOf(first).RawScore);
        Assert.Equal(100m, ResultOf(second).RawScore);
        Assert.Equal(50m, ResultOf(both).RawScore); // çift işaret yanlış sayılır
    }

    [Fact]
    public async Task Canceled_question_with_dynamic_points_is_shared_by_the_rest()
    {
        Questions(0, 0, 0, 0);
        Key("A", ["A", "", "C", "D"]);
        var s = Sheet("A", "AXCD");

        var summary = await GradeAsync();

        Assert.Equal([2], summary.CanceledQuestions);
        Assert.Equal(100m, ResultOf(s).RawScore); // 3 × 33,33…
    }

    [Fact]
    public async Task Canceled_question_with_fixed_points_is_given_to_everyone()
    {
        _exam.DistributePointsDynamically = false;
        Questions(10, 20, 30, 40);
        Key("A", ["A", "", "C", "D"]);
        var blank = Sheet("A", "----");

        await GradeAsync();

        Assert.Equal(20m, ResultOf(blank).RawScore);
    }

    [Fact]
    public async Task Unmatched_records_are_not_graded_and_roster_students_are_absent()
    {
        Questions(0, 0);
        Key("A", ["A", "B"]);
        var unmatched = Sheet("A", "AB", MatchStatus.SuggestedMatch);
        var absent = AbsentOnRoster();

        await GradeAsync();

        var u = ResultOf(unmatched);
        Assert.Equal(AttendanceStatus.Absent, u.Attendance);
        Assert.Null(u.RawScore);
        Assert.Equal(AttendanceStatus.Absent, ResultOf(absent).Attendance);
    }

    [Fact]
    public async Task Missing_booklet_key_leaves_sheet_ungraded_with_warning()
    {
        Questions(0, 0);
        _exam.BookletCount = 2;
        Key("A", ["A", "B"]);
        var s = Sheet("B", "AB");

        var summary = await GradeAsync();

        Assert.Equal(1, summary.SkippedCount);
        Assert.Contains(summary.Warnings, w => w.Contains("B kitapçığının"));
        var r = ResultOf(s);
        Assert.Equal(AttendanceStatus.Present, r.Attendance);
        Assert.Null(r.RawScore);
    }

    [Fact]
    public async Task Adjustments_are_added_and_clamped_to_max_score()
    {
        Questions(0, 0);
        Key("A", ["A", "B"]);
        var top = Sheet("A", "AB");
        var low = Sheet("A", "--");
        await GradeAsync();

        _db.ScoreAdjustments.Add(new ScoreAdjustment { ExamResultId = ResultOf(top).Id, Amount = 10, Reason = "bonus" });
        _db.ScoreAdjustments.Add(new ScoreAdjustment { ExamResultId = ResultOf(low).Id, Amount = 10, Reason = "bonus" });
        await _db.SaveChangesAsync();
        await new GradingService(_db).RecalculateFinalScoresAsync(_exam, CancellationToken.None);

        Assert.Equal(100m, ResultOf(top).RawScore);
        Assert.Equal(100m, ResultOf(top).FinalScore);
        Assert.Equal(0m, ResultOf(low).RawScore);
        Assert.Equal(10m, ResultOf(low).FinalScore);
    }

    [Fact]
    public async Task Regrading_after_key_change_updates_scores()
    {
        Questions(0, 0);
        Key("A", ["A", "B"]);
        var s = Sheet("A", "AA");
        await GradeAsync();
        Assert.Equal(50m, ResultOf(s).RawScore);

        var item = _db.AnswerKeyItems.Single(i => i.Position == 2);
        item.CorrectOptions = "A";
        await GradeAsync();

        Assert.Equal(100m, ResultOf(s).RawScore);
    }
}
