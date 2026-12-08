using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Application.Terms;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 1.5 Sürümlü not kuralları. Kabul kriteri 7: arşivdeki (ve kapalı) dönemler yeni ayarlardan etkilenmez.
/// </summary>
public class GradingRulesTests
{
    private readonly TestOrg _org = new();
    private GradingRulesService Rules => _org.Rules;

    /// <summary>Varsayılan kurallar; AA alt sınırı ve diğer alanlar değiştirilebilir.</summary>
    private GradingRulesRequest Request(AcademicTerm from, decimal aaMin = 90, string passing = "DD",
        decimal weak = 50, decimal good = 70, int weight = 40, decimal minFinal = 50) => new()
    {
        LetterGrades = GradingPolicy.DefaultLetterGrades.Select(b => b.Letter == "AA" ? b with { Min = aaMin } : b).ToList(),
        PassingLetter = passing, PassingScore = 50, MinFinalScore = minFinal, DefaultMidtermWeight = weight,
        OutcomeWeakThreshold = weak, OutcomeGoodThreshold = good, ApplyFromTermId = from.Id, Note = "Senato kararı"
    };

    private AcademicTerm Term(string year, Term season, TermStatus status = TermStatus.Open)
    {
        var term = new AcademicTerm
        {
            FacultyId = _org.Tech.Id, Year = year, Season = season, Status = status, GradingRuleSetId = _org.TechRules.Id
        };
        _org.Db.AcademicTerms.Add(term);
        _org.Db.SaveChanges();
        return term;
    }

    private Guid RulesOf(AcademicTerm term) => _org.Db.AcademicTerms.Single(t => t.Id == term.Id).GradingRuleSetId;

    [Fact]
    public async Task New_version_applies_to_open_terms_from_effective_term_but_not_to_closed_or_archived()
    {
        var archived = Term("2024-2025", Core.Enums.Term.Spring, TermStatus.Archived);
        var closed = Term("2025-2026", Core.Enums.Term.Fall, TermStatus.Closed);
        var earlierOpen = Term("2025-2026", Core.Enums.Term.Spring);   // yürürlükten önce, açık
        var later = Term("2027-2028", Core.Enums.Term.Fall);           // yürürlükten sonra, açık

        var v2 = await Rules.PublishAsync(Request(_org.TechTerm, aaMin: 95), default);

        Assert.Equal(2, v2.Version);
        Assert.Equal(v2.Id, RulesOf(_org.TechTerm));
        Assert.Equal(v2.Id, RulesOf(later));
        Assert.Equal(_org.TechRules.Id, RulesOf(earlierOpen));
        Assert.Equal(_org.TechRules.Id, RulesOf(closed));
        Assert.Equal(_org.TechRules.Id, RulesOf(archived));
        Assert.Equal(_org.EngRules.Id, RulesOf(_org.EngTerm)); // başka fakülte etkilenmez
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), v2.EffectiveDate); // tarih verilmezse yayım günü

        // Yönerge: "yürürlük tarihi ve dönem belirtilerek sürümlenir".
        var r = Request(_org.TechTerm, aaMin: 96);
        var v3 = await Rules.PublishAsync(new GradingRulesRequest
        {
            LetterGrades = r.LetterGrades, PassingLetter = r.PassingLetter, PassingScore = r.PassingScore, MinFinalScore = r.MinFinalScore,
            DefaultMidtermWeight = r.DefaultMidtermWeight, OutcomeWeakThreshold = r.OutcomeWeakThreshold,
            OutcomeGoodThreshold = r.OutcomeGoodThreshold, ApplyFromTermId = r.ApplyFromTermId, Note = r.Note,
            EffectiveDate = new DateOnly(2027, 2, 1)
        }, default);
        Assert.Equal(new DateOnly(2027, 2, 1), v3.EffectiveDate);
    }

    [Fact]
    public async Task Archived_term_keeps_its_letter_grades_after_rules_change()
    {
        var archived = Term("2024-2025", Core.Enums.Term.Spring, TermStatus.Archived);
        var oldCourse = _org.Course(_org.Cs, archived);
        var newCourse = _org.Course(_org.Cs);

        await Rules.PublishAsync(Request(_org.TechTerm, aaMin: 95), default);

        var oldPolicy = await Rules.ForCourseAsync(oldCourse.Id, default);
        var newPolicy = await Rules.ForCourseAsync(newCourse.Id, default);
        Assert.Equal("AA", oldPolicy.Letter(92));
        Assert.Equal("BA", newPolicy.Letter(92));
        Assert.Equal(1, oldPolicy.Version);
        Assert.Equal(2, newPolicy.Version);
    }

    [Fact]
    public async Task Term_grade_uses_the_course_term_rules()
    {
        var course = _org.Course(_org.Cs);
        await Rules.PublishAsync(Request(_org.TechTerm, minFinal: 60), default);

        var policy = await Rules.ForCourseAsync(course.Id, default);

        Assert.Equal("FF", TermGrade.Compute(80, 55, null, 40, policy).Letter); // 55 < 60
    }

    [Fact]
    public async Task New_term_starts_with_the_latest_version()
    {
        var v2 = await Rules.PublishAsync(Request(_org.TechTerm, aaMin: 95), default);

        var created = await new AcademicTermService(_org.Db, _org.Org, Rules)
            .CreateAsync(new AcademicTermRequest { Year = "2026-2027", Season = Core.Enums.Term.Spring }, default);

        Assert.Equal(v2.Id, _org.Db.AcademicTerms.Single(t => t.Id == created.Id).GradingRuleSetId);
    }

    [Fact]
    public async Task First_term_of_a_faculty_without_rules_gets_version_one_from_defaults()
    {
        var faculty = new Faculty { Name = "Yeni" };
        var department = new Department { Name = "Bölüm", FacultyId = faculty.Id, Faculty = faculty };
        var dean = new User { Email = "d@x", FullName = "d", Roles = UserRoles.Dean, DepartmentId = department.Id, PasswordHash = "x" };
        _org.Db.AddRange(faculty, department, dean);
        _org.Db.SaveChanges();
        _org.As(dean);

        var created = await new AcademicTermService(_org.Db, _org.Org, Rules)
            .CreateAsync(new AcademicTermRequest { Year = "2026-2027", Season = Core.Enums.Term.Fall }, default);

        var set = _org.Db.GradingRuleSets.Single(r => r.FacultyId == faculty.Id);
        Assert.Equal(1, set.Version);
        Assert.Equal(set.Id, _org.Db.AcademicTerms.Single(t => t.Id == created.Id).GradingRuleSetId);
    }

    [Fact]
    public async Task New_course_takes_default_midterm_weight_from_rules()
    {
        await Rules.PublishAsync(Request(_org.TechTerm, weight: 30), default);
        _org.As(_org.CsHead);

        var course = await _org.Courses.CreateAsync(new CourseRequest
        {
            Code = "BM300", Name = "Ağırlık", DepartmentId = _org.Cs.Id, AcademicTermId = _org.TechTerm.Id
        }, default);
        var explicitWeight = await _org.Courses.CreateAsync(new CourseRequest
        {
            Code = "BM301", Name = "Ağırlık", DepartmentId = _org.Cs.Id, AcademicTermId = _org.TechTerm.Id, MidtermWeight = 50
        }, default);

        Assert.Equal(30, course.MidtermWeight);
        Assert.Equal(50, explicitWeight.MidtermWeight);
    }

    [Fact]
    public async Task Outcome_thresholds_come_from_rules()
    {
        var course = _org.Course(_org.Cs);
        await Rules.PublishAsync(Request(_org.TechTerm, weak: 60, good: 80), default);
        var policy = await Rules.ForCourseAsync(course.Id, default);

        Assert.Equal("Yetersiz", policy.OutcomeLevel(55));
        Assert.Equal("Gelişmeli", policy.OutcomeLevel(75));
        Assert.Equal("Yeterli", policy.OutcomeLevel(80));
    }

    [Fact]
    public async Task Versions_are_listed_with_their_terms()
    {
        Term("2024-2025", Core.Enums.Term.Spring, TermStatus.Archived);
        await Rules.PublishAsync(Request(_org.TechTerm, aaMin: 95), default);

        var list = await Rules.ListAsync(default);

        Assert.Equal([2, 1], list.Select(v => v.Version));
        Assert.Contains("2026-2027 Güz (Açık)", list[0].Terms);
        Assert.Contains("2024-2025 Bahar (Arşiv)", list[1].Terms);
        Assert.Equal("2026-2027 Güz", list[0].EffectiveFrom);
        Assert.Equal(95, list[0].LetterGrades.Single(b => b.Letter == "AA").Min);
    }

    // ---------- Doğrulama ve yetki ----------

    [Fact]
    public async Task Closed_term_cannot_be_the_effective_term()
    {
        var closed = Term("2025-2026", Core.Enums.Term.Fall, TermStatus.Closed);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Rules.PublishAsync(Request(closed), default));
        Assert.Equal(nameof(GradingRulesRequest.ApplyFromTermId), ex.Field);
    }

    [Fact]
    public async Task Another_faculty_term_cannot_be_the_effective_term() =>
        await Assert.ThrowsAsync<BadRequestException>(() => Rules.PublishAsync(Request(_org.EngTerm), default));

    [Theory]
    [InlineData("XX", 50, 70)]   // geçer harf aralıklarda yok
    [InlineData("DD", 70, 70)]   // yetersiz eşiği yeterliden küçük değil
    public async Task Invalid_rules_are_rejected(string passing, decimal weak, decimal good) =>
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Rules.PublishAsync(Request(_org.TechTerm, passing: passing, weak: weak, good: good), default));

    [Fact]
    public async Task Bands_must_have_a_zero_floor_and_unique_letters()
    {
        var noZero = Request(_org.TechTerm);
        noZero = new GradingRulesRequest
        {
            LetterGrades = noZero.LetterGrades.Where(b => b.Min > 0).ToList(), PassingLetter = "DD",
            ApplyFromTermId = _org.TechTerm.Id, Note = "x x x"
        };
        await Assert.ThrowsAsync<BadRequestException>(() => Rules.PublishAsync(noZero, default));

        var duplicate = new GradingRulesRequest
        {
            LetterGrades = [new("AA", 50, 4), new("AA", 0, 0)], PassingLetter = "AA",
            ApplyFromTermId = _org.TechTerm.Id, Note = "x x x"
        };
        await Assert.ThrowsAsync<BadRequestException>(() => Rules.PublishAsync(duplicate, default));
    }

    [Fact]
    public async Task Only_dean_publishes_rules()
    {
        foreach (var user in new[] { _org.CsHead, _org.CsTeacher })
        {
            _org.As(user);
            await Assert.ThrowsAsync<ForbiddenException>(() => Rules.PublishAsync(Request(_org.TechTerm), default));
        }
        Assert.Equal(1, _org.Db.GradingRuleSets.Count(r => r.FacultyId == _org.Tech.Id));
    }

    [Fact]
    public void Term_order_is_year_then_fall_spring_summer()
    {
        AcademicTerm T(string y, Term s) => new() { Year = y, Season = s };

        Assert.True(GradingRulesService.IsSameOrLater(T("2026-2027", Core.Enums.Term.Spring), T("2026-2027", Core.Enums.Term.Fall)));
        Assert.True(GradingRulesService.IsSameOrLater(T("2027-2028", Core.Enums.Term.Fall), T("2026-2027", Core.Enums.Term.Summer)));
        Assert.False(GradingRulesService.IsSameOrLater(T("2026-2027", Core.Enums.Term.Fall), T("2026-2027", Core.Enums.Term.Spring)));
        Assert.True(GradingRulesService.IsSameOrLater(T("2026-2027", Core.Enums.Term.Fall), T("2026-2027", Core.Enums.Term.Fall)));
    }
}
