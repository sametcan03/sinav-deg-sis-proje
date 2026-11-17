using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 3.2 Dersin değerlendirme planı: bileşen ağırlıkları, bütünlemenin finalin yerine geçmesi,
/// tek finalli ve proje ağırlıklı dersler; dönem notu plana göre hesaplanır.
/// </summary>
public class AssessmentPlanTests
{
    private readonly GradingPolicy _policy = new();
    private readonly TestOrg _org = new();

    private static Dictionary<ExamType, decimal?> Scores(params (ExamType Type, decimal? Score)[] s) =>
        s.ToDictionary(x => x.Type, x => x.Score);

    private static AssessmentPlanRequest Request(params (string Type, int Weight)[] c) =>
        new() { Components = c.Select(x => new PlanItemDto(x.Type, x.Weight)).ToList() };

    [Fact]
    public void Components_are_weighted_by_plan()
    {
        var plan = AssessmentPlan.Validate([new(ExamType.Midterm, 30), new(ExamType.Homework, 10), new(ExamType.Project, 20), new(ExamType.Final, 40)]);
        var r = TermGrade.Compute(plan, Scores((ExamType.Midterm, 50), (ExamType.Homework, 100), (ExamType.Project, 80), (ExamType.Final, 70)), _policy);

        Assert.Equal(69m, r.Weighted); // 15 + 10 + 16 + 28
        Assert.Equal("Final", r.Used);
    }

    [Fact]
    public void Makeup_replaces_final_in_plan()
    {
        var plan = AssessmentPlan.Validate([new(ExamType.Project, 50), new(ExamType.Final, 50)]);
        var r = TermGrade.Compute(plan, Scores((ExamType.Project, 80), (ExamType.Final, 20), (ExamType.Makeup, 60)), _policy);

        Assert.Equal("Makeup", r.Used);
        Assert.Equal(70m, r.Weighted);
        Assert.Null(r.Note);
    }

    [Fact]
    public void Single_final_course_uses_final_only()
    {
        var plan = AssessmentPlan.Validate([new(ExamType.Final, 100)]);
        var r = TermGrade.Compute(plan, Scores((ExamType.Midterm, 0), (ExamType.Final, 85)), _policy);

        Assert.Equal(85m, r.Weighted);
        Assert.Equal(_policy.Letter(85), r.Letter);
    }

    [Fact]
    public void Project_only_course_has_no_final_rule()
    {
        var plan = AssessmentPlan.Validate([new(ExamType.Project, 70), new(ExamType.Homework, 30)]);
        var r = TermGrade.Compute(plan, Scores((ExamType.Project, 90), (ExamType.Homework, 60)), _policy);

        Assert.Equal(81m, r.Weighted);
        Assert.Null(r.Note);
        Assert.Equal(_policy.Letter(81), r.Letter);
    }

    [Fact]
    public void Final_rules_still_apply_with_plan()
    {
        var plan = AssessmentPlan.Validate([new(ExamType.Project, 60), new(ExamType.Final, 40)]);
        var absent = TermGrade.Compute(plan, Scores((ExamType.Project, 100)), _policy);
        Assert.Equal(_policy.Bands[^1].Letter, absent.Letter);
        Assert.NotNull(absent.Note);
    }

    [Fact]
    public void Default_plan_is_midterm_and_final()
    {
        var plan = AssessmentPlan.Read(null, 40);
        Assert.Equal([new(ExamType.Midterm, 40), new(ExamType.Final, 60)], plan);
        Assert.Equal([new AssessmentComponent(ExamType.Final, 100)], AssessmentPlan.Read(null, 0));
    }

    [Theory]
    [InlineData("Midterm", 40, "Final", 50)]   // toplam 90
    [InlineData("Makeup", 40, "Final", 60)]    // bütünleme plana girmez
    [InlineData("Final", 50, "Final", 50)]     // tekrar
    public void Invalid_plans_are_rejected(string t1, int w1, string t2, int w2) =>
        Assert.Throws<BadRequestException>(() => AssessmentPlan.Validate(
            [new(Enum.Parse<ExamType>(t1), w1), new(Enum.Parse<ExamType>(t2), w2)]));

    [Fact]
    public async Task Responsible_sets_plan_and_it_round_trips()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _org.As(_org.CsTeacher);

        var dto = await _org.Courses.SetAssessmentPlanAsync(course.Id, Request(("Final", 60), ("Project", 40), ("Quiz", 0)), default);

        Assert.Equal([new PlanItemDto("Project", 40), new PlanItemDto("Final", 60)], dto.Plan);
        Assert.Equal(0, dto.MidtermWeight);
        Assert.NotNull((await _org.Db.Courses.AsNoTracking().FirstAsync(c => c.Id == course.Id)).AssessmentPlan);
    }

    [Fact]
    public async Task Assistant_and_closed_term_cannot_change_plan()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _org.As(_org.CsTeacher);
        await _org.Courses.AddAssistantAsync(course.Id, _org.CsTeacher2.Id, default);

        _org.As(_org.CsTeacher2);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _org.Courses.SetAssessmentPlanAsync(course.Id, Request(("Final", 100)), default));

        _org.TechTerm.Status = TermStatus.Closed;
        await _org.Db.SaveChangesAsync();
        _org.As(_org.CsTeacher);
        await Assert.ThrowsAsync<ConflictException>(() =>
            _org.Courses.SetAssessmentPlanAsync(course.Id, Request(("Final", 100)), default));
    }
}
