using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 5.1 "Doğru/yanlış/boş oranları, şık tercihleri, açık uçlu puan dağılımı; yeterli veri varsa madde güçlük ve ayırt
/// edicilik." 5.2 "Ölçen soru sayısı, toplam puan, başarı oranı, ilişkili öğrenci sayısı; ... Başarı eşikleri
/// ayarlanabilir; hiç ölçülmeyen çıktılar 'Ölçülmedi / Yetersiz veri' olarak işaretlenir."
/// </summary>
public class ItemAnalysisTests
{
    private readonly TestOrg _org = new();
    private ReportService Reports => new(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), new RecordingAi("{}"), _org.Rules);

    /// <summary>
    /// İki soruluk sınav (anahtar A A). n öğrenci; k. öğrenci (0'dan) S1'i k &lt; correct1, S2'yi k &lt; correct2 ise doğru yapar.
    /// Puana göre sıralı: üst grup ilk öğrenciler.
    /// </summary>
    private Exam McExam(int students, int correct1, int correct2, bool linkSecondOutcome = true)
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        var exam = new Exam { CourseId = course.Id, Name = "Vize", Format = ExamFormat.MultipleChoice, QuestionCount = 2, MaxScore = 2, BookletCount = 1 };
        _org.Db.Exams.Add(exam);
        var qs = Enumerable.Range(1, 2).Select(n => new ExamQuestion { ExamId = exam.Id, Number = n, MaxPoints = 1 }).ToList();
        _org.Db.ExamQuestions.AddRange(qs);
        var key = new AnswerKey { ExamId = exam.Id, Booklet = "A" };
        key.Items.Add(new AnswerKeyItem { AnswerKeyId = key.Id, Position = 1, CorrectOptions = "A" });
        key.Items.Add(new AnswerKeyItem { AnswerKeyId = key.Id, Position = 2, CorrectOptions = "A" });
        _org.Db.AnswerKeys.Add(key);
        var o1 = new LearningOutcome { CourseId = course.Id, Number = 1, Description = "Bir" };
        var o2 = new LearningOutcome { CourseId = course.Id, Number = 2, Description = "İki" };
        var o3 = new LearningOutcome { CourseId = course.Id, Number = 3, Description = "Hiç ölçülmeyen" };
        _org.Db.LearningOutcomes.AddRange(o1, o2, o3);
        _org.Db.QuestionOutcomes.Add(new QuestionOutcome { ExamQuestionId = qs[0].Id, LearningOutcomeId = o1.Id });
        if (linkSecondOutcome)
            _org.Db.QuestionOutcomes.Add(new QuestionOutcome { ExamQuestionId = qs[1].Id, LearningOutcomeId = o2.Id });
        for (var k = 0; k < students; k++)
        {
            var student = new Student { StudentNo = $"2033{k:00000}", FullName = $"Öğrenci {k}" };
            _org.Db.Students.Add(student);
            var r = new ExamResult { ExamId = exam.Id, StudentId = student.Id, Attendance = AttendanceStatus.Present };
            r.Answers.Add(new ExamAnswer { ExamQuestionId = qs[0].Id, GivenOption = k < correct1 ? "A" : "B", Score = k < correct1 ? 1 : 0 });
            r.Answers.Add(new ExamAnswer { ExamQuestionId = qs[1].Id, GivenOption = k < correct2 ? "A" : "C", Score = k < correct2 ? 1 : 0 });
            r.RawScore = r.Answers.Sum(a => a.Score);
            _org.Db.ExamResults.Add(r);
        }
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
        return exam;
    }

    [Fact]
    public async Task Difficulty_and_discrimination_need_enough_students()
    {
        var r = await Reports.BuildAsync(McExam(9, 6, 3).Id, default);

        Assert.All(r.Questions, q =>
        {
            Assert.Null(q.Difficulty);
            Assert.Null(q.Discrimination);
            Assert.Equal(ReportService.InsufficientData, q.DifficultyLevel);
            Assert.Equal(ReportService.InsufficientData, q.DiscriminationLevel);
        });
        Assert.Equal(66.7m, r.Questions[0].CorrectRate); // oranlar yine hesaplanır
        Assert.Contains(r.Warnings, w => w.Contains("en az 10 öğrenci"));
    }

    [Fact]
    public async Task Difficulty_and_discrimination_with_ten_students()
    {
        // 10 öğrenci, gruplar 3'er kişi. S1: 7 doğru (üst 3/3, alt 0/3); S2: 2 doğru (üst 2/3, alt 0/3).
        var r = await Reports.BuildAsync(McExam(10, 7, 2).Id, default);
        var (q1, q2) = (r.Questions[0], r.Questions[1]);

        Assert.Equal(0.70m, q1.Difficulty);
        Assert.Equal("Kolay", q1.DifficultyLevel);
        Assert.Equal(1.00m, q1.Discrimination);
        Assert.Equal("Çok iyi", q1.DiscriminationLevel);
        Assert.Equal(0.20m, q2.Difficulty);
        Assert.Equal("Zor", q2.DifficultyLevel);
        Assert.Equal(0.67m, q2.Discrimination);
        Assert.DoesNotContain(r.Warnings, w => w.Contains("en az 10 öğrenci"));
    }

    [Theory]
    [InlineData(0.10, "Çok zor")]
    [InlineData(0.39, "Zor")]
    [InlineData(0.50, "Orta")]
    [InlineData(0.79, "Kolay")]
    [InlineData(0.80, "Çok kolay")]
    public void Difficulty_levels(double p, string level) => Assert.Equal(level, ReportService.DifficultyLevel((decimal)p));

    [Theory]
    [InlineData(-0.1, "Negatif")]
    [InlineData(0.1, "Zayıf")]
    [InlineData(0.25, "Düzeltilmeli")]
    [InlineData(0.35, "İyi")]
    [InlineData(0.40, "Çok iyi")]
    public void Discrimination_levels(double d, string level) => Assert.Equal(level, ReportService.DiscriminationLevel((decimal)d));

    [Fact]
    public async Task Outcome_shows_student_count_and_unmeasured_or_insufficient_data()
    {
        var r = await Reports.BuildAsync(McExam(10, 7, 2).Id, default);
        var (o1, o3) = (r.Outcomes.Single(o => o.Code == "ÖÇ1"), r.Outcomes.Single(o => o.Code == "ÖÇ3"));
        Assert.Equal([1], o1.QuestionNumbers);   // ölçen soru sayısı
        Assert.Equal(1m, o1.Points);             // toplam puan
        Assert.Equal(70m, o1.SuccessRate);
        Assert.Equal(10, o1.StudentCount);       // ilişkili öğrenci
        Assert.Equal("Ölçülmedi", o3.Level);
        Assert.Equal(0, o3.StudentCount);

        // Soru var ama sonuç yok: "Yetersiz veri".
        var empty = await Reports.BuildAsync(McExam(0, 0, 0).Id, default);
        Assert.Equal(ReportService.InsufficientData, empty.Outcomes.Single(o => o.Code == "ÖÇ1").Level);
        Assert.Equal("Ölçülmedi", empty.Outcomes.Single(o => o.Code == "ÖÇ3").Level);
    }

    [Fact]
    public async Task Outcome_thresholds_follow_the_rules()
    {
        _org.TechRules.OutcomeWeakThreshold = 75;
        _org.TechRules.OutcomeGoodThreshold = 90;
        _org.Db.SaveChanges();

        var r = await Reports.BuildAsync(McExam(10, 7, 2).Id, default);
        var o1 = r.Outcomes.Single(o => o.Code == "ÖÇ1");
        Assert.Equal(75m, o1.Threshold);
        Assert.Equal("Yetersiz", o1.Level);                    // %70 < 75
        Assert.Equal(30m, o1.StudentsBelowThresholdRate);       // 3 öğrenci S1'i yanlış yaptı
        Assert.Equal(75m, r.Outcomes.Single(o => o.Code == "ÖÇ3").Threshold);
    }
}
