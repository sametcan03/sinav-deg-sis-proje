using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Terms;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>1.2 Akademik dönem: fakülteye bağlı dönemler; kapalı ve arşivdeki dönemde veri değişmez.</summary>
public class AcademicTermTests
{
    private readonly TestOrg _org = new();
    private AcademicTermService Terms => new(_org.Db, _org.Org, _org.Rules);

    private AcademicTerm Term(TermStatus status, Faculty? faculty = null, Term season = Core.Enums.Term.Spring)
    {
        var term = new AcademicTerm
        {
            FacultyId = (faculty ?? _org.Tech).Id, Year = "2026-2027", Season = season, Status = status,
            GradingRuleSetId = (faculty ?? _org.Tech) == _org.Eng ? _org.EngRules.Id : _org.TechRules.Id
        };
        _org.Db.AcademicTerms.Add(term);
        _org.Db.SaveChanges();
        return term;
    }

    // ---------- Dönem yaşam döngüsü ----------

    [Fact]
    public async Task Dean_opens_term_in_own_faculty()
    {
        var created = await Terms.CreateAsync(new AcademicTermRequest { Year = "2026-2027", Season = Core.Enums.Term.Spring }, default);

        Assert.Equal("Open", created.Status);
        Assert.Equal(_org.Tech.Id, _org.Db.AcademicTerms.Single(t => t.Id == created.Id).FacultyId);
    }

    [Fact]
    public async Task Each_faculty_has_its_own_terms()
    {
        // Mühendislik'te 2026-2027 Güz zaten var; Teknoloji'de de var. İkisi ayrı kayıt.
        Assert.Single(await Terms.ListAsync(default));
        _org.As(_org.EngDean);
        var eng = await Terms.ListAsync(default);

        Assert.Single(eng);
        Assert.Equal(_org.EngTerm.Id, eng[0].Id);
    }

    [Theory]
    [InlineData("2026")]
    [InlineData("2026-2028")]
    [InlineData("2027-2026")]
    [InlineData("abcd-efgh")]
    public async Task Invalid_year_is_rejected(string year)
    {
        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            Terms.CreateAsync(new AcademicTermRequest { Year = year, Season = Core.Enums.Term.Fall }, default));
        Assert.Equal("Year", ex.Field);
    }

    [Fact]
    public async Task Same_term_cannot_be_opened_twice_in_a_faculty() =>
        await Assert.ThrowsAsync<ConflictException>(() =>
            Terms.CreateAsync(new AcademicTermRequest { Year = "2026-2027", Season = Core.Enums.Term.Fall }, default));

    [Fact]
    public async Task Term_goes_open_closed_reopened_closed_archived()
    {
        var id = _org.TechTerm.Id;

        var closed = await Terms.CloseAsync(id, default);
        Assert.Equal("Closed", closed.Status);
        Assert.NotNull(closed.ClosedAt);

        Assert.Equal("Open", (await Terms.ReopenAsync(id, default)).Status);
        await Terms.CloseAsync(id, default);

        var archived = await Terms.ArchiveAsync(id, default);
        Assert.Equal("Archived", archived.Status);
        Assert.NotNull(archived.ArchivedAt);
    }

    [Fact]
    public async Task Open_term_cannot_be_archived_directly() =>
        await Assert.ThrowsAsync<ConflictException>(() => Terms.ArchiveAsync(_org.TechTerm.Id, default));

    [Fact]
    public async Task Archive_is_final()
    {
        var term = Term(TermStatus.Archived);

        await Assert.ThrowsAsync<ConflictException>(() => Terms.ReopenAsync(term.Id, default));
        await Assert.ThrowsAsync<ConflictException>(() => Terms.CloseAsync(term.Id, default));
    }

    [Fact]
    public async Task Only_dean_manages_terms()
    {
        foreach (var user in new[] { _org.CsHead, _org.CsTeacher })
        {
            _org.As(user);
            await Assert.ThrowsAsync<ForbiddenException>(() => Terms.CloseAsync(_org.TechTerm.Id, default));
            await Assert.ThrowsAsync<ForbiddenException>(() =>
                Terms.CreateAsync(new AcademicTermRequest { Year = "2030-2031", Season = Core.Enums.Term.Fall }, default));
        }
    }

    [Fact]
    public async Task Dean_cannot_touch_another_faculty_term()
    {
        _org.As(_org.EngDean);

        await Assert.ThrowsAsync<NotFoundException>(() => Terms.CloseAsync(_org.TechTerm.Id, default));
        Assert.Equal(TermStatus.Open, _org.Db.AcademicTerms.Single(t => t.Id == _org.TechTerm.Id).Status);
    }

    [Fact]
    public async Task Term_with_courses_cannot_be_deleted()
    {
        _org.Course(_org.Cs);

        await Assert.ThrowsAsync<ConflictException>(() => Terms.DeleteAsync(_org.TechTerm.Id, default));
    }

    [Fact]
    public async Task Empty_term_can_be_deleted()
    {
        var term = Term(TermStatus.Open);

        await Terms.DeleteAsync(term.Id, default);

        Assert.DoesNotContain(_org.Db.AcademicTerms, t => t.Id == term.Id);
    }

    // ---------- Kapalı ve arşivdeki dönemde veri değişmez ----------

    [Theory]
    [InlineData(TermStatus.Closed)]
    [InlineData(TermStatus.Archived)]
    public async Task Exam_of_closed_or_archived_term_cannot_be_changed(TermStatus status)
    {
        var exam = _org.Exam(_org.Course(_org.Cs, Term(status), _org.CsTeacher));
        _org.As(_org.CsTeacher);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => _org.Access.GetManageableAsync(exam.Id, default));
        Assert.Contains(status == TermStatus.Archived ? "arşivlendi" : "kapalı", ex.Message);
    }

    [Fact]
    public async Task Closing_the_term_freezes_exams_but_keeps_them_visible()
    {
        var exam = _org.Exam(_org.Course(_org.Cs, null, _org.CsTeacher));
        _org.As(_org.CsTeacher);
        await _org.Access.GetManageableAsync(exam.Id, default);

        _org.As(_org.TechDean);
        await Terms.CloseAsync(_org.TechTerm.Id, default);
        _org.As(_org.CsTeacher);

        await Assert.ThrowsAsync<ConflictException>(() => _org.Access.GetManageableAsync(exam.Id, default));
        Assert.Equal(exam.Id, (await _org.Access.GetVisibleAsync(exam.Id, default)).Id);
        Assert.False(await _org.Scope.CanManageAsync(exam.CourseId, default));
    }

    [Fact]
    public async Task Course_cannot_be_added_to_closed_term()
    {
        var closed = Term(TermStatus.Closed);
        _org.As(_org.CsHead);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _org.Courses.CreateAsync(new CourseRequest
        {
            Code = "BM201", Name = "Yeni", AcademicTermId = closed.Id, DepartmentId = _org.Cs.Id
        }, default));
        Assert.Equal(nameof(CourseRequest.AcademicTermId), ex.Field);
    }

    [Fact]
    public async Task Course_cannot_use_another_faculty_term()
    {
        _org.As(_org.CsHead);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _org.Courses.CreateAsync(new CourseRequest
        {
            Code = "BM202", Name = "Yeni", AcademicTermId = _org.EngTerm.Id, DepartmentId = _org.Cs.Id
        }, default));
        Assert.Equal(nameof(CourseRequest.AcademicTermId), ex.Field);
    }

    [Fact]
    public async Task Weights_of_closed_term_course_cannot_be_changed()
    {
        var course = _org.Course(_org.Cs, Term(TermStatus.Closed), _org.CsTeacher);
        _org.As(_org.CsTeacher);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _org.Courses.SetMidtermWeightAsync(course.Id, new CourseWeightRequest { MidtermWeight = 50 }, default));
        Assert.Equal(40, _org.Db.Courses.Single(c => c.Id == course.Id).MidtermWeight);
    }

    [Fact]
    public async Task Instructor_assignment_is_blocked_in_closed_term()
    {
        var course = _org.Course(_org.Cs, Term(TermStatus.Closed));
        _org.As(_org.CsHead);

        await Assert.ThrowsAsync<ConflictException>(() => _org.Courses.AddInstructorAsync(course.Id, _org.CsTeacher.Id, default));
    }
}
