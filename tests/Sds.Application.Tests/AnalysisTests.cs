using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// Aşama 5: 5.1 şık dağılımı, açık uçlu puan dağılımı, KR-20; 5.2 çıktı hesabının gösterimi ve öğrenci bazında
/// çıktı başarısı; 5.3 örnek kâğıtlar ve kimlik gizleme; 5.4 önceki dönemlerle karşılaştırma.
/// </summary>
public class AnalysisTests
{
    private readonly TestOrg _org = new();

    private ReportService Reports => new(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), new RecordingAi("{}"), _org.Rules);

    /// <summary>3 soruluk çoktan seçmeli sınav (anahtar A A A), dört öğrenci: 3, 2, 1, 0 doğru.</summary>
    private (Course Course, Exam Exam, List<ExamQuestion> Questions) McExam(AcademicTerm? term = null, string code = "BM101")
    {
        var course = _org.Course(_org.Cs, term, _org.CsTeacher);
        course.Code = code;
        var exam = new Exam { CourseId = course.Id, Name = "Vize", Type = ExamType.Midterm, Format = ExamFormat.MultipleChoice, QuestionCount = 3, MaxScore = 3, BookletCount = 1 };
        _org.Db.Exams.Add(exam);
        var qs = Enumerable.Range(1, 3).Select(n => new ExamQuestion { ExamId = exam.Id, Number = n, MaxPoints = 1 }).ToList();
        _org.Db.ExamQuestions.AddRange(qs);
        var key = new AnswerKey { ExamId = exam.Id, Booklet = "A" };
        for (var i = 1; i <= 3; i++)
            key.Items.Add(new AnswerKeyItem { AnswerKeyId = key.Id, Position = i, CorrectOptions = "A" });
        _org.Db.AnswerKeys.Add(key);
        var o1 = new LearningOutcome { CourseId = course.Id, Number = 1, Description = "Önermeleri açıklar" };
        _org.Db.LearningOutcomes.Add(o1);
        foreach (var q in qs)
            _org.Db.QuestionOutcomes.Add(new QuestionOutcome { ExamQuestionId = q.Id, LearningOutcomeId = o1.Id });
        string[][] sheets = [["A", "A", "A"], ["A", "A", "B"], ["A", "C", null!], ["B", "B", "*"]];
        for (var s = 0; s < sheets.Length; s++)
        {
            var student = new Student { StudentNo = $"20330100{s}", FullName = $"Öğrenci Adı {s}" };
            _org.Db.Students.Add(student);
            var result = new ExamResult { ExamId = exam.Id, StudentId = student.Id, Attendance = AttendanceStatus.Present };
            for (var i = 0; i < 3; i++)
                result.Answers.Add(new ExamAnswer { ExamQuestionId = qs[i].Id, GivenOption = sheets[s][i], Score = sheets[s][i] == "A" ? 1 : 0 });
            result.RawScore = result.Answers.Sum(a => a.Score);
            _org.Db.ExamResults.Add(result);
        }
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
        return (course, exam, qs);
    }

    [Fact]
    public async Task Kr20_option_distribution_and_outcome_breakdown()
    {
        var (_, exam, _) = McExam();
        var r = await Reports.BuildAsync(exam.Id, default);

        Assert.Equal("KR-20", r.Reliability!.Method);
        Assert.Equal(0.75m, r.Reliability.Coefficient); // 3/2 · (1 - 0,625 / 1,25)
        Assert.Equal("Yeterli", r.Reliability.Interpretation);

        var q3 = r.Questions.Single(q => q.Number == 3).OptionRates!;
        Assert.Equal(25m, q3["A"]);
        Assert.Equal(25m, q3["B"]);
        Assert.Equal(25m, q3["Boş"]);
        Assert.Equal(25m, q3["Çoklu/geçersiz"]);
        Assert.Equal(0m, q3["E"]);

        var oc = r.Outcomes.Single();
        Assert.Equal(3, oc.Contributions!.Count);
        Assert.Equal([75m, 50m, 25m], oc.Contributions.Select(c => c.SuccessRate));
        Assert.Equal(50m, oc.SuccessRate);
        Assert.Equal(50m, oc.Threshold);
    }

    [Fact]
    public async Task Open_ended_score_bins_and_alpha()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        var exam = new Exam { CourseId = course.Id, Name = "Ödev", Format = ExamFormat.OpenEnded, QuestionCount = 2, MaxScore = 20, BookletCount = 1, DistributePointsDynamically = false };
        _org.Db.Exams.Add(exam);
        var q1 = new ExamQuestion { ExamId = exam.Id, Number = 1, MaxPoints = 10 };
        var q2 = new ExamQuestion { ExamId = exam.Id, Number = 2, MaxPoints = 10 };
        _org.Db.ExamQuestions.AddRange(q1, q2);
        decimal[][] scores = [[10, 9], [6, 5], [2, 3], [0, 0]];
        foreach (var (s, i) in scores.Select((s, i) => (s, i)))
        {
            var st = new Student { StudentNo = $"30000000{i}", FullName = "X Y" };
            _org.Db.Students.Add(st);
            var res = new ExamResult { ExamId = exam.Id, StudentId = st.Id, Attendance = AttendanceStatus.Present, RawScore = s.Sum() };
            res.Answers.Add(new ExamAnswer { ExamQuestionId = q1.Id, Score = s[0] });
            res.Answers.Add(new ExamAnswer { ExamQuestionId = q2.Id, Score = s[1] });
            _org.Db.ExamResults.Add(res);
        }
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);

        var r = await Reports.BuildAsync(exam.Id, default);

        var bins = r.Questions.Single(q => q.Number == 1).ScoreBins!.ToDictionary(b => b.Label, b => b.Count);
        Assert.Equal((1, 1, 0, 1, 0, 1), (bins["0"], bins["%1–25"], bins["%26–50"], bins["%51–75"], bins["%76–99"], bins["Tam puan"]));
        Assert.Equal("Cronbach alfa", r.Reliability!.Method);
        Assert.True(r.Reliability.Coefficient > 0.9m);
    }

    [Fact]
    public async Task Student_outcomes_and_anonymous_samples()
    {
        var (_, exam, _) = McExam();

        var named = await Reports.BuildStudentAnalysisAsync(exam.Id, anonymize: false, default);
        Assert.Equal(["ÖÇ1"], named.OutcomeCodes);
        Assert.Equal([100m, 66.7m, 33.3m, 0m], named.Students.Select(s => s.Rates["ÖÇ1"]!.Value));
        Assert.Equal("203301000", named.Students[0].StudentNo);
        Assert.Equal(2, named.Students.Count(s => s.WeakCount == 1)); // %50 altı

        var anon = await Reports.BuildStudentAnalysisAsync(exam.Id, anonymize: true, default);
        Assert.All(anon.Students, s => Assert.StartsWith("Ö-", s.StudentNo));
        Assert.DoesNotContain(anon.Students, s => s.FullName.Contains("Adı"));

        Assert.Equal(["Yüksek", "Orta", "Düşük"], named.Samples.Select(s => s.Band));
        Assert.Equal([3m, 1m, 0m], named.Samples.Select(s => s.Score));
        Assert.Equal(("A", "A"), (named.Samples[0].Answers[0].Given, named.Samples[0].Answers[0].Correct));
        Assert.DoesNotContain(named.Samples, s => s.Label.Contains("Adı") || s.Label.Contains("2033"));
    }

    [Fact]
    public async Task Previous_terms_are_compared_and_changed_outcomes_flagged()
    {
        var old = new AcademicTerm { FacultyId = _org.Tech.Id, Year = "2025-2026", Season = Term.Spring, GradingRuleSetId = _org.TechRules.Id, Status = TermStatus.Closed };
        _org.Db.AcademicTerms.Add(old);
        _org.Db.SaveChanges();
        var (oldCourse, _, _) = McExam(old);
        var (newCourse, _, _) = McExam();
        // Bu dönemde ÖÇ1'in tanımı değişti.
        var current = _org.Db.LearningOutcomes.Single(o => o.CourseId == newCourse.Id);
        current.Description = "Önermeleri ve niceleyicileri açıklar";
        _org.Db.SaveChanges();

        var cmp = await new TermComparisonService(_org.Db, _org.Scope, new TermReportService(_org.Db, _org.Scope, _org.Rules, Reports))
            .CompareAsync(newCourse.Id, default);

        Assert.Equal(["2025-2026 Bahar", "2026-2027 Güz"], cmp.Terms.Select(t => t.Label));
        Assert.True(cmp.Terms[1].IsCurrent);
        var row = cmp.Outcomes.Single();
        Assert.Equal(("Changed", (string?)null), (row.Cells[0].Change, row.Cells[1].Change));
        Assert.Equal(50m, row.Cells[0].SuccessRate);
        Assert.Equal(50m, row.Cells[1].SuccessRate);
        Assert.Contains(cmp.Notes, n => n.Contains("tanım farklıydı"));
        Assert.NotEqual(oldCourse.Id, newCourse.Id);
    }

    [Fact]
    public async Task Student_result_shows_outcome_success_with_levels()
    {
        var (_, exam, _) = McExam();
        var results = _org.Db.ExamResults.Where(r => r.ExamId == exam.Id).Select(r => new { r.Id, r.RawScore }).ToList();

        var best = await Reports.StudentOutcomesAsync(exam.Id, results.Single(r => r.RawScore == 3).Id, default);
        var two = await Reports.StudentOutcomesAsync(exam.Id, results.Single(r => r.RawScore == 2).Id, default);

        Assert.Equal(("ÖÇ1", 100m, "Yeterli"), (best.Single().Code, best.Single().SuccessRate, best.Single().Level));
        Assert.Equal("Önermeleri açıklar", best.Single().Description);
        Assert.Equal((66.7m, "Gelişmeli"), (two.Single().SuccessRate, two.Single().Level));
        await Assert.ThrowsAsync<Sds.Application.Common.NotFoundException>(() => Reports.StudentOutcomesAsync(exam.Id, Guid.NewGuid(), default));
    }

    [Fact]
    public async Task Collective_reports_hide_identities_unless_asked()
    {
        var (course, exam, _) = McExam();

        var sheet = await Reports.BuildScoreSheetAsync(exam.Id, default);
        Assert.Equal(["Ö-001", "Ö-002", "Ö-003", "Ö-004"], sheet.Students.Select(s => s.StudentNo));
        Assert.DoesNotContain(sheet.Students, s => s.FullName.StartsWith("Öğrenci Adı"));
        Assert.Equal([3m, 2m, 1m, 0m], sheet.Students.Select(s => s.Score)); // değerler aynı
        var named = await Reports.BuildScoreSheetAsync(exam.Id, anonymize: false, default);
        Assert.Equal("203301000", named.Students[0].StudentNo);

        var term = await new TermReportService(_org.Db, _org.Scope, _org.Rules, Reports).BuildAsync(course.Id, default);
        var anon = TermReportService.Anonymize(term);
        Assert.Equal(term.Students.Count, anon.Students.Count);
        Assert.All(anon.Students, s => Assert.StartsWith("Ö-", s.StudentNo));
        Assert.DoesNotContain(anon.Students, s => term.Students.Any(t => t.FullName == s.FullName || t.StudentNo == s.StudentNo));
        Assert.Equal(term.Students.Select(s => s.Weighted).OrderDescending(), anon.Students.Select(s => s.Weighted));
        Assert.Equal(term.Summary, anon.Summary);
    }
}
