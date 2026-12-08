using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.Improvements;
using Sds.Application.Recovery;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.Infrastructure.Word;

namespace Sds.Application.Tests;

/// <summary>
/// Aşama 7: 7.1 Word raporu, 7.2 bölüm/fakülte raporu ve tamamlanma, 7.3 MÜDEK önlemi ve sonraki dönem etkisi,
/// 7.4 soru bankası, 7.5 geri dönüşüm ve puan değişikliğini geri alma.
/// </summary>
public class OrganizationTests
{
    private readonly TestOrg _org = new();
    private readonly AcademicTerm _old;

    public OrganizationTests()
    {
        _old = new AcademicTerm { FacultyId = _org.Tech.Id, Year = "2025-2026", Season = Term.Spring, GradingRuleSetId = _org.TechRules.Id };
        _org.Db.AcademicTerms.Add(_old);
        _org.Db.SaveChanges();
    }

    private ReportService Reports => new(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), new RecordingAi("{}"), _org.Rules);
    private TermReportService Terms => new(_org.Db, _org.Scope, _org.Rules, Reports);

    /// <summary>BM101 dersi, 2 soruluk vize (S1 metni sabit), ÖÇ1'e bağlı; <paramref name="correct"/> öğrenci S1'i doğru yapar (4 öğrenciden).</summary>
    private (Course Course, Exam Exam) Course(AcademicTerm term, int correct, ExamStatus status = ExamStatus.Completed)
    {
        var course = new Course { Code = "BM101", Name = "Ayrık", DepartmentId = _org.Cs.Id, AcademicTermId = term.Id };
        _org.Db.Courses.Add(course);
        _org.Db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, UserId = _org.CsTeacher.Id });
        var exam = new Exam { CourseId = course.Id, Name = "Vize", Type = ExamType.Midterm, Format = ExamFormat.MultipleChoice, QuestionCount = 2, MaxScore = 100, BookletCount = 1, Status = status };
        _org.Db.Exams.Add(exam);
        var q1 = new ExamQuestion { ExamId = exam.Id, Number = 1, MaxPoints = 50, Text = "Önerme  nedir?" };
        var q2 = new ExamQuestion { ExamId = exam.Id, Number = 2, MaxPoints = 50, Text = $"Soru {Guid.NewGuid()}" };
        _org.Db.ExamQuestions.AddRange(q1, q2);
        var o = new LearningOutcome { CourseId = course.Id, Number = 1, Description = "Önermeleri açıklar" };
        _org.Db.LearningOutcomes.Add(o);
        _org.Db.QuestionOutcomes.AddRange(new QuestionOutcome { ExamQuestionId = q1.Id, LearningOutcomeId = o.Id },
            new QuestionOutcome { ExamQuestionId = q2.Id, LearningOutcomeId = o.Id });
        for (var s = 0; s < 4; s++)
        {
            var st = new Student { StudentNo = $"40000{term.Year[..4]}{s}", FullName = "A B" };
            _org.Db.Students.Add(st);
            var r = new ExamResult { ExamId = exam.Id, StudentId = st.Id, Attendance = AttendanceStatus.Present };
            r.Answers.Add(new ExamAnswer { ExamQuestionId = q1.Id, GivenOption = s < correct ? "A" : "B", Score = s < correct ? 50 : 0 });
            r.Answers.Add(new ExamAnswer { ExamQuestionId = q2.Id, GivenOption = "B", Score = 0 });
            r.RawScore = r.Answers.Sum(a => a.Score);
            _org.Db.ExamResults.Add(r);
        }
        _org.Db.SaveChanges();
        return (course, exam);
    }

    [Fact]
    public async Task Measure_effect_is_measured_in_next_term_and_bank_tracks_reuse()
    {
        var (oldCourse, oldExam) = Course(_old, correct: 1);   // ÖÇ1 %12,5
        var (newCourse, newExam) = Course(_org.TechTerm, correct: 3); // ÖÇ1 %37,5
        _org.As(_org.CsTeacher);
        var improvements = new ImprovementService(_org.Db, _org.Current, _org.Access, Reports);
        await improvements.AddOwnAsync(oldExam.Id, new OwnEvaluationRequest { Text = "Önermeler için ek uygulama", OutcomeNumber = 1 }, default);
        _old.Status = TermStatus.Closed;
        await _org.Db.SaveChangesAsync();

        var cmp = await new TermComparisonService(_org.Db, _org.Scope, Terms).CompareAsync(newCourse.Id, default);
        var m = cmp.Measures!.Single();
        Assert.Equal(("2025-2026 Bahar", 12.5m, "2026-2027 Güz", 37.5m, 25m), (m.TermLabel, m.Baseline!.Value, m.NextTermLabel, m.NextRate!.Value, m.Effect!.Value));
        Assert.Equal("25 puan arttı", m.EffectNote);

        var bank = await new QuestionBankService(_org.Db, _org.Scope, Reports).BankAsync(newCourse.Id, default);
        var reused = bank.Questions.Single(q => q.Usages.Count == 2);
        Assert.Equal([25m, 75m], reused.Usages.Select(u => u.CorrectRate)); // "Önerme nedir?" iki dönemde
        Assert.Equal(50m, reused.AverageRate);
        Assert.Equal(["ÖÇ1"], reused.OutcomeCodes);
        var history = await new QuestionBankService(_org.Db, _org.Scope, Reports).HistoryForExamAsync(newExam.Id, default);
        Assert.Equal(25m, history[1].Single().CorrectRate);
        Assert.False(history.ContainsKey(2));
        Assert.NotEqual(oldCourse.Id, newCourse.Id);
    }

    [Fact]
    public async Task Measure_effect_is_listed_for_every_later_term()
    {
        var older = new AcademicTerm { FacultyId = _org.Tech.Id, Year = "2024-2025", Season = Term.Spring, GradingRuleSetId = _org.TechRules.Id };
        _org.Db.AcademicTerms.Add(older);
        _org.Db.SaveChanges();
        var (_, olderExam) = Course(older, correct: 0);        // ÖÇ1 %0
        Course(_old, correct: 1);                               // %12,5
        var (current, _) = Course(_org.TechTerm, correct: 3);   // %37,5
        _org.As(_org.CsTeacher);
        await new ImprovementService(_org.Db, _org.Current, _org.Access, Reports)
            .AddOwnAsync(olderExam.Id, new OwnEvaluationRequest { Text = "Ek uygulama", OutcomeNumber = 1 }, default);
        older.Status = TermStatus.Closed;
        _old.Status = TermStatus.Closed;
        await _org.Db.SaveChangesAsync();

        var m = (await new TermComparisonService(_org.Db, _org.Scope, Terms).CompareAsync(current.Id, default)).Measures!.Single();
        Assert.Equal(("2025-2026 Bahar", 12.5m), (m.NextTermLabel, m.NextRate!.Value));
        Assert.Equal([("2025-2026 Bahar", (decimal?)12.5m, (decimal?)12.5m), ("2026-2027 Güz", 37.5m, 37.5m)],
            m.Effects!.Select(e => (e.TermLabel, e.Rate, e.Effect)));
    }

    [Fact]
    public async Task Compare_can_select_a_past_term_from_the_database()
    {
        var empty = new AcademicTerm { FacultyId = _org.Tech.Id, Year = "2023-2024", Season = Term.Fall, GradingRuleSetId = _org.TechRules.Id };
        var older = new AcademicTerm { FacultyId = _org.Tech.Id, Year = "2024-2025", Season = Term.Spring, GradingRuleSetId = _org.TechRules.Id };
        _org.Db.AcademicTerms.AddRange(empty, older);
        _org.Db.SaveChanges();
        var (olderCourse, _) = Course(older, correct: 0);
        Course(_old, correct: 1);
        var (current, _) = Course(_org.TechTerm, correct: 3);
        _org.As(_org.CsTeacher);
        var service = new TermComparisonService(_org.Db, _org.Scope, Terms);

        var all = await service.CompareAsync(current.Id, default);
        Assert.Equal(3, all.Terms.Count);
        Assert.Equal(["2026-2027 Güz", "2025-2026 Bahar", "2024-2025 Bahar", "2023-2024 Güz"], all.TermOptions!.Select(o => o.Label));
        Assert.Equal(olderCourse.Id, all.TermOptions!.Single(o => o.TermId == older.Id).CourseId);

        var picked = await service.CompareAsync(current.Id, default, older.Id);
        Assert.Equal(["2024-2025 Bahar", "2026-2027 Güz"], picked.Terms.Select(t => t.Label));
        Assert.Equal(older.Id, picked.SelectedTermId);
        Assert.Equal(2, picked.Outcomes.Single().Cells.Count);
        Assert.Equal([0m, 37.5m], picked.Outcomes.Single().Cells.Select(c => c.SuccessRate!.Value));

        var none = await service.CompareAsync(current.Id, default, empty.Id);
        Assert.Equal(["2026-2027 Güz"], none.Terms.Select(t => t.Label));
        Assert.Contains(none.Notes, n => n.Contains("2023-2024 Güz döneminde bu ders"));
    }

    [Fact]
    public async Task Question_bank_hides_other_sections_draft_exams()
    {
        var (mine, _) = Course(_org.TechTerm, correct: 2);
        var other = new Course { Code = "BM101", Name = "Ayrık", DepartmentId = _org.Cs.Id, AcademicTermId = _org.TechTerm.Id };
        _org.Db.Courses.Add(other);
        var draft = new Exam { CourseId = other.Id, Name = "Final", Type = ExamType.Final, QuestionCount = 1, MaxScore = 100, Status = ExamStatus.Draft };
        _org.Db.Exams.Add(draft);
        _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = draft.Id, Number = 1, MaxPoints = 100, Text = "Gizli final sorusu" });
        _org.Db.CourseInstructors.Add(new CourseInstructor { CourseId = other.Id, UserId = _org.CsTeacher.Id });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
        var service = new QuestionBankService(_org.Db, _org.Scope, Reports);

        Assert.DoesNotContain((await service.BankAsync(mine.Id, default)).Questions, q => q.Text.Contains("Gizli"));
        Assert.Contains((await service.BankAsync(other.Id, default)).Questions, q => q.Text.Contains("Gizli")); // kendi taslağı görünür
    }

    [Fact]
    public async Task Department_and_faculty_reports_track_completion_by_scope()
    {
        var (done, doneExam) = Course(_org.TechTerm, 2);
        var draftCourse = new Course { Code = "BM102", Name = "Taslak", DepartmentId = _org.Cs.Id, AcademicTermId = _org.TechTerm.Id };
        _org.Db.Courses.Add(draftCourse);
        _org.Db.Exams.Add(new Exam { CourseId = draftCourse.Id, Name = "Vize", Type = ExamType.Midterm, QuestionCount = 1, MaxScore = 100 });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
        await new ImprovementService(_org.Db, _org.Current, _org.Access, Reports)
            .AddOwnAsync(doneExam.Id, new OwnEvaluationRequest { Text = "Değerlendirme yazıldı" }, default);
        // Planı yalnız vize olan ders (final yok uyarısı çıkmasın).
        done.AssessmentPlan = AssessmentPlan.Serialize([new AssessmentComponent(ExamType.Midterm, 100)]);
        await _org.Db.SaveChangesAsync();

        _org.As(_org.CsHead);
        var dept = await new OrganizationReportService(_org.Db, _org.Org, Terms).DepartmentAsync(null, null, default);
        Assert.Equal("2026-2027 Güz", dept.TermLabel);
        var row = dept.Courses.Single(c => c.Code == "BM101");
        Assert.True(row.Completed, string.Join("; ", row.Missing));
        var draft = dept.Courses.Single(c => c.Code == "BM102");
        Assert.False(draft.Completed);
        Assert.Contains("1 sınav taslakta", draft.Missing);
        Assert.Contains("Değerlendirme/önlem yazılmadı", draft.Missing);
        // Geçmiş dönem seçilebilir (7.2 geçmiş dönemlerin karşılaştırılması); Bölüm Başkanı yalnız kendi bölümünü seçer.
        Assert.Equal(["2026-2027 Güz", "2025-2026 Bahar"], dept.TermOptions!.Select(t => t.Label));
        Assert.Equal([_org.Cs.Id], dept.DepartmentOptions!.Select(d => d.Id));
        var past = await new OrganizationReportService(_org.Db, _org.Org, Terms).DepartmentAsync(null, _old.Id, default);
        Assert.Equal(("2025-2026 Bahar", _old.Id), (past.TermLabel, past.TermId!.Value));
        Assert.Empty(past.Courses);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            new OrganizationReportService(_org.Db, _org.Org, Terms).DepartmentAsync(_org.Ee.Id, null, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => new OrganizationReportService(_org.Db, _org.Org, Terms).FacultyAsync(null, default));

        _org.As(_org.TechDean);
        var faculty = await new OrganizationReportService(_org.Db, _org.Org, Terms).FacultyAsync(null, default);
        Assert.True((await new OrganizationReportService(_org.Db, _org.Org, Terms).DepartmentAsync(_org.Cs.Id, null, default)).DepartmentOptions!.Count > 1);
        Assert.Equal((2, 1), (faculty.Departments.Single().CourseCount, faculty.Departments.Single().CompletedCount));
        _org.As(_org.EngDean);
        Assert.Empty((await new OrganizationReportService(_org.Db, _org.Org, Terms).FacultyAsync(null, default)).Courses);
    }

    [Fact]
    public async Task Deleted_exam_is_restored_and_score_change_undone()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        var exam = new Exam { CourseId = course.Id, Name = "Ödev", Type = ExamType.Homework, Format = ExamFormat.OpenEnded, QuestionCount = 1, MaxScore = 10, BookletCount = 1 };
        _org.Db.Exams.Add(exam);
        _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = exam.Id, Number = 1, MaxPoints = 10 });
        var st = new Student { StudentNo = "500000001", FullName = "C D" };
        _org.Db.Students.Add(st);
        _org.Db.ExamStudents.Add(new ExamStudent { ExamId = exam.Id, StudentId = st.Id });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
        var grading = new GradingService(_org.Db);
        var grid = new ScoreGridService(_org.Db, _org.Current, _org.Access, grading);
        var openEnded = new OpenEndedScoreService(_org.Db, _org.Current, _org.Access, null!, grading);
        var recovery = new RecoveryService(_org.Db, _org.Current, _org.Org, _org.Scope, grid, openEnded);
        ScoreGridRequest Row(decimal v) => new() { Rows = [new ScoreGridRowRequest { StudentId = st.Id, Scores = [v] }], Reason = "Yeniden okundu" };

        await grid.SaveAsync(exam.Id, Row(6), default);
        await grid.SaveAsync(exam.Id, Row(9), default);
        var change = (await grid.HistoryAsync(exam.Id, default)).Single();
        await recovery.UndoScoreChangeAsync(exam.Id, change.Id, default);
        Assert.Equal(6m, (await grid.GetAsync(exam.Id, default)).Rows.Single().Scores[0]);
        Assert.Contains(await grid.HistoryAsync(exam.Id, default), h => h.Reason!.StartsWith("Geri alındı"));
        await Assert.ThrowsAsync<ConflictException>(() => recovery.UndoScoreChangeAsync(exam.Id, change.Id, default)); // artık 9 değil

        // Sil, listede gör, başkası geri yükleyemez, sahibi geri yükler.
        exam.IsDeleted = true;
        exam.DeletedAt = DateTime.UtcNow;
        exam.DeletedByUserId = _org.CsTeacher.Id;
        await _org.Db.SaveChangesAsync();
        Assert.Contains(await recovery.DeletedAsync(default), d => d.Id == exam.Id && d.Kind == "Exam");
        _org.As(_org.EeTeacher);
        await Assert.ThrowsAsync<ForbiddenException>(() => new RecoveryService(_org.Db, _org.Current, _org.Org, _org.Scope, grid, openEnded).RestoreExamAsync(exam.Id, default));
        _org.As(_org.CsTeacher);
        await recovery.RestoreExamAsync(exam.Id, default);
        Assert.True(await _org.Db.Exams.AnyAsync(e => e.Id == exam.Id));
    }

    [Fact]
    public async Task Word_report_carries_screen_values()
    {
        var (_, exam) = Course(_org.TechTerm, 2);
        _org.As(_org.CsTeacher);
        var report = await Reports.BuildAsync(exam.Id, default);
        var bytes = new OpenXmlWordRenderer().ExamReport(report, []);
        using var doc = WordprocessingDocument.Open(new MemoryStream(bytes), false);
        var text = doc.MainDocumentPart!.Document.Body!.InnerText;
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        Assert.Contains(report.Summary.Mean.ToString("0.##", tr), text);
        Assert.Contains($"%{report.Outcomes.Single().SuccessRate!.Value.ToString("0.##", tr)}", text);
        Assert.Contains("Sınav Analiz Raporu", text);
        Assert.DoesNotContain("400002026", text); // sınav raporunda öğrenci numarası yok

        var term = new OpenXmlWordRenderer().TermReport(await Terms.BuildAsync(exam.CourseId, default));
        using var tdoc = WordprocessingDocument.Open(new MemoryStream(term), false);
        Assert.Contains("Dönem Analiz Raporu", tdoc.MainDocumentPart!.Document.Body!.InnerText);
    }
}
