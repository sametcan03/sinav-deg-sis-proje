using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 5.4 "Dersin değerlendirme planına göre birleşik sonuçlar (tek final veya proje ağırlıklı dersler dâhil) ve önceki
/// dönemlerle karşılaştırma; değişen çıktı tanımları belirtilir." Her dönem kendi planıyla hesaplanır; plan farklıysa
/// karşılaştırmada belirtilir.
/// </summary>
public class TermCompareTests
{
    private readonly TestOrg _org = new();

    private TermComparisonService Compare()
    {
        var reports = new ReportService(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), new RecordingAi("{}"), _org.Rules);
        return new TermComparisonService(_org.Db, _org.Scope, new TermReportService(_org.Db, _org.Scope, _org.Rules, reports));
    }

    [Fact]
    public async Task Each_term_shows_its_own_plan_and_differences_are_noted()
    {
        var old = new AcademicTerm { FacultyId = _org.Tech.Id, Year = "2025-2026", Season = Term.Spring, GradingRuleSetId = _org.TechRules.Id, Status = TermStatus.Closed };
        _org.Db.AcademicTerms.Add(old);
        _org.Db.SaveChanges();
        var oldCourse = _org.Course(_org.Cs, old, _org.CsTeacher);
        var newCourse = _org.Course(_org.Cs, null, _org.CsTeacher);
        oldCourse.Code = newCourse.Code = "BM201";
        oldCourse.AssessmentPlan = AssessmentPlan.Serialize(AssessmentPlan.Legacy(40));              // vize %40, final %60
        newCourse.AssessmentPlan = AssessmentPlan.Serialize([new(ExamType.Project, 60), new(ExamType.Final, 40)]); // proje ağırlıklı
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);

        var cmp = await Compare().CompareAsync(newCourse.Id, default);

        Assert.Equal(["Vize %40 · Final %60", "Proje %60 · Final %40"], cmp.Terms.Select(t => t.Plan));
        Assert.Contains(cmp.Notes, n => n.Contains("2025-2026 Bahar döneminin değerlendirme planı farklıydı")
                                        && n.Contains("Vize %40 · Final %60") && n.Contains("bu dönem Proje %60 · Final %40"));
    }

    [Fact]
    public async Task Same_plan_adds_no_note()
    {
        var old = new AcademicTerm { FacultyId = _org.Tech.Id, Year = "2025-2026", Season = Term.Spring, GradingRuleSetId = _org.TechRules.Id, Status = TermStatus.Closed };
        _org.Db.AcademicTerms.Add(old);
        _org.Db.SaveChanges();
        var oldCourse = _org.Course(_org.Cs, old, _org.CsTeacher);
        var newCourse = _org.Course(_org.Cs, null, _org.CsTeacher);
        oldCourse.Code = newCourse.Code = "BM202";
        oldCourse.AssessmentPlan = newCourse.AssessmentPlan = AssessmentPlan.Serialize([new(ExamType.Midterm, 30, 2), new(ExamType.Final, 70)]);
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);

        var cmp = await Compare().CompareAsync(newCourse.Id, default);

        Assert.All(cmp.Terms, t => Assert.Equal("Vize (2) %30 · Final %70", t.Plan));
        Assert.DoesNotContain(cmp.Notes, n => n.Contains("planı farklıydı"));
    }
}
