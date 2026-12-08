using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 3.3 Karma sınav (1..k çoktan seçmeli, k+1..n açık uçlu), 3.4 puan tablosu ve gerekçe,
/// 3.5 cevap anahtarı sürümleri.
/// </summary>
public class MixedExamTests
{
    private readonly TestOrg _org = new();
    private readonly Course _course;
    private readonly Exam _exam;
    private readonly Student _ali = new() { StudentNo = "100000001", FullName = "Ali" };
    private readonly Student _ayse = new() { StudentNo = "100000002", FullName = "Ayşe" };

    public MixedExamTests()
    {
        _course = _org.Course(_org.Cs, null, _org.CsTeacher);
        // 4 soru, 100 puan: 1-2 çoktan seçmeli (25'er), 3-4 açık uçlu (25'er).
        _exam = new Exam
        {
            CourseId = _course.Id, Name = "Karma Vize", Format = ExamFormat.Mixed, QuestionCount = 4, MultipleChoiceCount = 2,
            MaxScore = 100, BookletCount = 1, DistributePointsDynamically = true
        };
        _org.Db.Exams.Add(_exam);
        for (var n = 1; n <= 4; n++)
            _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = n, MaxPoints = 25 });
        _org.Db.Students.AddRange(_ali, _ayse);
        _org.Db.ExamStudents.AddRange(new ExamStudent { ExamId = _exam.Id, StudentId = _ali.Id },
            new ExamStudent { ExamId = _exam.Id, StudentId = _ayse.Id });
        _org.Db.OpticalRecords.Add(new OpticalRecord
        {
            ExamId = _exam.Id, RowNumber = 1, Booklet = "A", RawAnswers = "AB", MatchStatus = MatchStatus.AutoMatched,
            SuggestedStudentId = _ali.Id
        });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
    }

    private GradingService Grading => new(_org.Db);
    private ScoreGridService Grid => new(_org.Db, _org.Current, _org.Access, Grading);
    private AnswerKeyService Keys => new(_org.Db, _org.Access, Grading, _org.Current);

    private static ScoreGridRequest Rows(params (Guid Student, decimal?[] Scores)[] rows) =>
        new() { Rows = rows.Select(r => new ScoreGridRowRequest { StudentId = r.Student, Scores = r.Scores.ToList() }).ToList() };

    private ExamResult Result(Student s) => _org.Db.ExamResults.Include(r => r.Answers).AsNoTracking().Single(r => r.StudentId == s.Id);

    [Fact]
    public async Task Mixed_exam_adds_optical_and_open_scores()
    {
        // Anahtar: 1=A, 2=C. Ali 1'i doğru, 2'yi yanlış yaptı → 25 puan.
        await Keys.SetAsync(_exam.Id, "A", new AnswerKeyRequest { Answers = ["A", "C"] }, default);
        await Grading.GradeAsync(_exam, default);
        Assert.Equal(25m, Result(_ali).RawScore);

        // Açık uçlu: Ali 20 + 10, Ayşe (optikte yok) yalnızca açık uçlu 15 + 5.
        await Grid.SaveAsync(_exam.Id, Rows((_ali.Id, [20, 10]), (_ayse.Id, [15, 5])), default);

        Assert.Equal(55m, Result(_ali).RawScore);
        Assert.Equal(AttendanceStatus.Present, Result(_ayse).Attendance);
        Assert.Equal(20m, Result(_ayse).RawScore);

        // Optik yeniden puanlanınca açık uçlu puanlar korunur.
        await Keys.SetAsync(_exam.Id, "A", new AnswerKeyRequest { Answers = ["A", "B"] }, default);
        await Grading.GradeAsync(_exam, default);
        Assert.Equal(80m, Result(_ali).RawScore);
    }

    [Fact]
    public async Task Answer_key_covers_only_multiple_choice_part()
    {
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Keys.SetAsync(_exam.Id, "A", new AnswerKeyRequest { Answers = ["A", "B", "C", "D"] }, default));
    }

    [Fact]
    public async Task Grid_shows_only_open_questions_and_validates_points()
    {
        var grid = await Grid.GetAsync(_exam.Id, default);
        Assert.Equal([3, 4], grid.Questions.Select(q => q.Number));
        Assert.Equal(2, grid.Rows.Count);

        await Assert.ThrowsAsync<BadRequestException>(() => Grid.SaveAsync(_exam.Id, Rows((_ali.Id, [30, 0])), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Grid.SaveAsync(_exam.Id, Rows((_ali.Id, [10])), default));
    }

    [Fact]
    public async Task Every_change_of_an_entered_score_needs_reason_and_is_logged()
    {
        await Grid.SaveAsync(_exam.Id, Rows((_ali.Id, [20, 10])), default);
        Assert.Empty(_org.Db.ScoreChanges); // ilk giriş değişiklik sayılmaz, gerekçe istemez

        // Taslakta da tamamlanmışta da: girilmiş puan değişiyorsa gerekçe zorunlu (yönerge: her değişiklikte gerekçe).
        await Assert.ThrowsAsync<BadRequestException>(() => Grid.SaveAsync(_exam.Id, Rows((_ali.Id, [18, 10])), default));
        Assert.Empty(_org.Db.ScoreChanges);
        await Grid.SaveAsync(_exam.Id, new ScoreGridRequest
            { Rows = [new ScoreGridRowRequest { StudentId = _ali.Id, Scores = [18, 10] }], Reason = "Okuma hatası" }, default);
        Assert.Single(_org.Db.ScoreChanges);

        _exam.Status = ExamStatus.Completed;
        await _org.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<BadRequestException>(() => Grid.SaveAsync(_exam.Id, new ScoreGridRequest
            { Rows = [new ScoreGridRowRequest { StudentId = _ali.Id, Scores = [22, 10] }], Reason = "kısa" }, default));

        var changed = await Grid.SaveAsync(_exam.Id, new ScoreGridRequest
        {
            Rows = [new ScoreGridRowRequest { StudentId = _ali.Id, Scores = [22, null] }], Reason = "İtiraz sonrası yeniden okundu"
        }, default);
        Assert.Equal(2, changed); // 3. soru 18→22, 4. soru 10→girilmedi

        var history = await Grid.HistoryAsync(_exam.Id, default);
        Assert.Equal(3, history.Count);
        Assert.All(history, h => Assert.False(string.IsNullOrEmpty(h.Reason)));
        var q3 = history.Single(h => h.QuestionNumber == 3 && h.NewScore == 22);
        Assert.Equal(("İtiraz sonrası yeniden okundu", 18m), (q3.Reason, q3.OldScore!.Value));
        Assert.Null(history.Single(h => h.QuestionNumber == 4).NewScore);
        Assert.All(history, h => Assert.False(string.IsNullOrEmpty(h.ChangedBy)));
    }

    [Fact]
    public async Task Assistant_cannot_see_other_course_grid_and_locked_exam_rejects_changes()
    {
        _org.As(_org.EeTeacher);
        await Assert.ThrowsAsync<NotFoundException>(() => Grid.GetAsync(_exam.Id, default));

        _org.As(_org.CsTeacher);
        _exam.Status = ExamStatus.Locked;
        await _org.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<ConflictException>(() => Grid.SaveAsync(_exam.Id, Rows((_ali.Id, [1, 1])), default));
    }

    [Fact]
    public async Task Answer_key_saves_are_versioned()
    {
        await Keys.SetAsync(_exam.Id, "A", new AnswerKeyRequest { Answers = ["A", "C"] }, default);
        await Keys.SetAsync(_exam.Id, "A", new AnswerKeyRequest { Answers = ["A", "C"] }, default); // aynı içerik: yeni sürüm yok
        await Keys.SetAsync(_exam.Id, "A", new AnswerKeyRequest { Answers = ["A", "B"] }, default);

        var versions = await Keys.VersionsAsync(_exam.Id, default);
        Assert.Equal([2, 1], versions.Select(v => v.Version));
        Assert.Contains("\"B\"", versions[0].Content);
        Assert.Contains("\"C\"", versions[1].Content); // eski sürüm değişmeden durur
    }
}
