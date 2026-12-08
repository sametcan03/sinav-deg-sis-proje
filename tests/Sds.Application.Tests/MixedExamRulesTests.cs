using Sds.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 3.3 Karma sınav, yönergedeki puanlama kurallarıyla: ham not soru puanlarından (optik + açık uçlu), iptal soru,
/// birden fazla doğru şık, farklı kitapçık, bonus ve sınıf listesi; sonuç sayıları yalnız çoktan seçmeli kısımda;
/// veri varken soru düzeni değiştirilemez; rapor iki kısmı kendi türüne göre analiz eder.
/// </summary>
public class MixedExamRulesTests
{
    private readonly TestOrg _org = new();
    private readonly Exam _exam;
    private readonly List<Student> _s = [];

    /// <summary>6 soru, 60 puan (10'ar): 1–4 çoktan seçmeli (A, B kitapçığı), 5–6 açık uçlu.</summary>
    public MixedExamRulesTests()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _exam = new Exam
        {
            CourseId = course.Id, Name = "Karma", Type = ExamType.Midterm, Format = ExamFormat.Mixed, QuestionCount = 6,
            MultipleChoiceCount = 4, MaxScore = 60, BookletCount = 2, DistributePointsDynamically = true,
            AllowMultipleCorrectOptions = true, CreatedByUserId = _org.CsTeacher.Id
        };
        _org.Db.Exams.Add(_exam);
        for (var n = 1; n <= 6; n++)
            _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = n, MaxPoints = 10 });
        for (var i = 0; i < 3; i++)
        {
            var st = new Student { StudentNo = $"80000000{i}", FullName = $"Öğrenci {i}" };
            _s.Add(st);
            _org.Db.ExamStudents.Add(new ExamStudent { ExamId = _exam.Id, StudentId = st.Id });
        }
        _org.Db.Students.AddRange(_s);
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
    }

    private GradingService Grading => new(_org.Db);
    private AnswerKeyService Keys => new(_org.Db, _org.Access, Grading, _org.Current);
    private ScoreGridService Grid => new(_org.Db, _org.Current, _org.Access, Grading);
    private ResultService Results => new(_org.Db, _org.Access, Grading, new OpticalImportService(_org.Db, _org.Current, _org.Access, Grading), _org.Rules);

    private void Sheet(int student, string booklet, string answers) => _org.Db.OpticalRecords.Add(new OpticalRecord
    {
        ExamId = _exam.Id, RowNumber = student + 1, Booklet = booklet, RawAnswers = answers,
        MatchStatus = MatchStatus.AutoMatched, SuggestedStudentId = _s[student].Id
    });

    private async Task Open(params (int Student, decimal? Q5, decimal? Q6)[] rows) =>
        await Grid.SaveAsync(_exam.Id, new ScoreGridRequest
        {
            Rows = rows.Select(r => new ScoreGridRowRequest { StudentId = _s[r.Student].Id, Scores = [r.Q5, r.Q6] }).ToList()
        }, default);

    private ExamResult Result(int i) => _org.Db.ExamResults.Include(r => r.Answers).AsNoTracking().Single(r => r.StudentId == _s[i].Id);

    /// <summary>A anahtarı: 1=A, 2=BC (iki doğru), 3=C, 4=D. B kitapçığında sıra ters (B'nin 1. sırası A'nın 4. sorusu).</summary>
    private async Task KeysAsync(string q3 = "C")
    {
        await Keys.SetAsync(_exam.Id, "A", new AnswerKeyRequest { Answers = ["A", "BC", q3, "D"] }, default);
        await Keys.SetAsync(_exam.Id, "B", new AnswerKeyRequest { Answers = ["D", q3, "BC", "A"], QuestionOrder = [4, 3, 2, 1] }, default);
    }

    [Fact]
    public async Task Booklets_and_multiple_correct_options_in_optical_part_open_part_added()
    {
        await KeysAsync();
        Sheet(0, "A", "ACCD");     // 4 doğru (2. soruda C de doğru)
        Sheet(1, "B", "DCBA");     // B sırasıyla: 4=D, 3=C, 2=B, 1=A → 4 doğru
        Sheet(2, "A", "AB*?");     // 1, 2 doğru; 3 çift işaret, 4 tanınmayan → 20
        await _org.Db.SaveChangesAsync();
        await Grading.GradeAsync(_exam, default);
        await Open((0, 10, 5), (1, 0, 0), (2, 7.5m, null));

        Assert.Equal(55m, Result(0).RawScore);   // 40 + 15
        Assert.Equal(40m, Result(1).RawScore);   // 40 + 0
        Assert.Equal(27.5m, Result(2).RawScore); // 20 + 7,5
        // B kitapçığı cevapları asıl (A) soru numarasına çevrildi.
        var q = _org.Db.ExamQuestions.AsNoTracking().Where(x => x.ExamId == _exam.Id).ToDictionary(x => x.Number, x => x.Id);
        Assert.Equal("A", Result(1).Answers.Single(a => a.ExamQuestionId == q[1]).GivenOption);
    }

    [Fact]
    public async Task Canceled_optical_question_gives_full_points_and_keeps_total()
    {
        await KeysAsync(q3: "");   // 3. soru iptal
        Sheet(0, "A", "AB-D");
        await _org.Db.SaveChangesAsync();
        await Grading.GradeAsync(_exam, default);
        await Open((0, 10, 10));

        Assert.Equal(60m, Result(0).RawScore); // iptal edilen 3. sorunun 10 puanı herkese; toplam yine 60'ı aşmaz
        var points = GradingService.QuestionPoints(_exam, _org.Db.ExamQuestions.Where(x => x.ExamId == _exam.Id).ToList(), [3]);
        Assert.Equal(60m, points.Values.Sum());
        Assert.Equal(10m, points[5]);          // açık uçlu tavan değişmez
    }

    [Fact]
    public async Task Bonus_is_added_and_clamped_to_max_score()
    {
        await KeysAsync();
        Sheet(0, "A", "ABCD");
        Sheet(1, "A", "A---");
        await _org.Db.SaveChangesAsync();
        await Grading.GradeAsync(_exam, default);
        await Open((0, 10, 8), (1, 2, 0));

        await new AdjustmentService(_org.Db, _org.Current, _org.Access, null!, Grading)
            .AddBonusAsync(_exam.Id, new BonusRequest { Amount = 5, Reason = "Proje katkısı" }, default);

        Assert.Equal((58m, 60m), (Result(0).RawScore!.Value, Result(0).FinalScore!.Value)); // 58 + 5 → 60 tavan
        Assert.Equal((12m, 17m), (Result(1).RawScore!.Value, Result(1).FinalScore!.Value));
        Assert.Equal(AttendanceStatus.Absent, Result(2).Attendance); // sınıf listesinde, optikte ve tabloda yok
    }

    private sealed class AuditWriter : IAuditLogWriter
    {
        public List<AuditEntry> Entries { get; } = [];
        public Task WriteAsync(AuditEntry entry, CancellationToken ct) { Entries.Add(entry); return Task.CompletedTask; }
    }

    [Fact]
    public async Task Removing_bonus_from_completed_exam_needs_a_reason_and_is_audited()
    {
        await KeysAsync();
        Sheet(0, "A", "ABCD");
        await _org.Db.SaveChangesAsync();
        await Grading.GradeAsync(_exam, default);
        await Open((0, 2, 0));
        var audit = new AuditWriter();
        var service = new AdjustmentService(_org.Db, _org.Current, _org.Access, null!, Grading, audit);
        await service.AddBonusAsync(_exam.Id, new BonusRequest { Amount = 5, Reason = "Katılım" }, default);
        _exam.Status = ExamStatus.Completed;
        await _org.Db.SaveChangesAsync();

        // Yönerge 3: her not değişikliğinde gerekçe saklanır.
        await Assert.ThrowsAsync<BadRequestException>(() => service.ClearAsync(_exam.Id, null, default));
        Assert.Equal(47m, Result(0).FinalScore);
        await service.ClearAsync(_exam.Id, null, default, "Yanlış öğrenciye verilmişti");
        Assert.Equal(42m, Result(0).FinalScore);
        var entry = Assert.Single(audit.Entries);
        Assert.Contains("Yanlış öğrenciye verilmişti", entry.Summary);
    }

    [Fact]
    public async Task Result_counts_cover_only_optical_part()
    {
        await KeysAsync();
        Sheet(0, "A", "AB-D");  // 3 doğru, 1 boş
        await _org.Db.SaveChangesAsync();
        await Grading.GradeAsync(_exam, default);
        await Open((0, 10, 0));

        var r = (await Results.ListAsync(_exam.Id, default)).Single(x => x.StudentId == _s[0].Id);
        Assert.Equal((3, 0, 1), (r.CorrectCount, r.WrongCount, r.BlankCount)); // açık uçlu 5–6 sayılmaz
    }

    [Fact]
    public async Task Question_layout_cannot_change_after_data()
    {
        var exams = new ExamService(_org.Db, _org.Current, _org.Scope, _org.Access, Grading,
            new OpticalImportService(_org.Db, _org.Current, _org.Access, Grading));
        ExamRequest Req(int k, int n = 6) => new()
        {
            Name = "Karma", ExamDate = new DateOnly(2026, 11, 1), Type = ExamType.Midterm, Format = ExamFormat.Mixed,
            QuestionCount = n, MultipleChoiceCount = k, MaxScore = 60, BookletCount = 2, DistributePointsDynamically = true,
            AllowMultipleCorrectOptions = true
        };
        // Sınıf listesi dışında veri yokken k değişebilir (sınıf listesi de veri sayılır; önce listeyi kaldır).
        _org.Db.ExamStudents.RemoveRange(_org.Db.ExamStudents.Where(x => x.ExamId == _exam.Id));
        await _org.Db.SaveChangesAsync();
        var dto = await exams.UpdateAsync(_exam.Id, Req(3), default);
        Assert.Equal(3, dto.MultipleChoiceCount);

        await Open();  // boş kayıt değil; optik ekleyerek veri oluştur
        Sheet(0, "A", "ABC");
        await _org.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<BadRequestException>(() => exams.UpdateAsync(_exam.Id, Req(4), default));
        await Assert.ThrowsAsync<BadRequestException>(() => exams.UpdateAsync(_exam.Id, Req(3, 7), default));
    }

    [Fact]
    public async Task Report_analyses_each_part_by_its_own_kind()
    {
        await KeysAsync();
        Sheet(0, "A", "ABCD");
        Sheet(1, "A", "BBCA");
        Sheet(2, "A", "A---");
        await _org.Db.SaveChangesAsync();
        await Grading.GradeAsync(_exam, default);
        await Open((0, 10, 10), (1, 5, 0), (2, 0, 2.5m));

        var report = await new ReportService(_org.Db, _org.Current, _org.Access, Grading, new RecordingAi("{}"), _org.Rules)
            .BuildAsync(_exam.Id, default);

        Assert.All(report.Questions.Where(q => q.Number <= 4), q => Assert.NotNull(q.OptionRates));
        Assert.All(report.Questions.Where(q => q.Number > 4), q => Assert.NotNull(q.ScoreBins));
        Assert.Equal(50m, report.Questions.Single(q => q.Number == 5).CorrectRate); // (10 + 5 + 0) / 30
        Assert.Equal("Cronbach alfa", report.Reliability!.Method);                   // karma: puan üzerinden
        Assert.Equal(3, report.Exam.StudentCount);
    }
}
