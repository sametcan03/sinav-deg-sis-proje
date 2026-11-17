using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Terms;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;

namespace Sds.Application.Tests;

public class AcademicTermTests
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FakeCurrentUser _user = new();
    private readonly AcademicTermService _terms;
    private readonly CourseScope _scope;

    public AcademicTermTests()
    {
        _terms = new AcademicTermService(_db, _user);
        _scope = new CourseScope(_db, _user);
    }

    private async Task<AcademicTerm> TermAsync(TermStatus status = TermStatus.Open, string year = "2026-2027", Term season = Term.Fall)
    {
        var term = new AcademicTerm { Year = year, Season = season, Status = status };
        _db.AcademicTerms.Add(term);
        await _db.SaveChangesAsync();
        return term;
    }

    private async Task<(Course Course, Exam Exam)> CourseWithExamAsync(AcademicTerm term)
    {
        var faculty = new Faculty { Name = "Teknoloji" };
        var department = new Department { Name = "Bilgisayar", FacultyId = faculty.Id, Faculty = faculty };
        var course = new Course { Code = "BM101", Name = "Test", AcademicTermId = term.Id, DepartmentId = department.Id };
        var exam = new Exam { CourseId = course.Id, Name = "Vize" };
        _db.AddRange(faculty, department, course, exam);
        await _db.SaveChangesAsync();
        return (course, exam);
    }

    // ---------- Dönem yaşam döngüsü ----------

    [Fact]
    public async Task New_term_is_open()
    {
        var created = await _terms.CreateAsync(new AcademicTermRequest { Year = "2026-2027", Season = Term.Spring }, default);

        Assert.Equal("Open", created.Status);
        Assert.Equal("Spring", created.Season);
    }

    [Theory]
    [InlineData("2026")]
    [InlineData("2026-2028")]
    [InlineData("2027-2026")]
    [InlineData("abcd-efgh")]
    public async Task Invalid_year_is_rejected(string year)
    {
        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            _terms.CreateAsync(new AcademicTermRequest { Year = year, Season = Term.Fall }, default));
        Assert.Equal("Year", ex.Field);
    }

    [Fact]
    public async Task Same_year_and_season_cannot_be_opened_twice()
    {
        await TermAsync();

        await Assert.ThrowsAsync<ConflictException>(() =>
            _terms.CreateAsync(new AcademicTermRequest { Year = "2026-2027", Season = Term.Fall }, default));
    }

    [Fact]
    public async Task Term_goes_open_closed_reopened_closed_archived()
    {
        var term = await TermAsync();

        var closed = await _terms.CloseAsync(term.Id, default);
        Assert.Equal("Closed", closed.Status);
        Assert.NotNull(closed.ClosedAt);

        Assert.Equal("Open", (await _terms.ReopenAsync(term.Id, default)).Status);
        await _terms.CloseAsync(term.Id, default);

        var archived = await _terms.ArchiveAsync(term.Id, default);
        Assert.Equal("Archived", archived.Status);
        Assert.NotNull(archived.ArchivedAt);
    }

    [Fact]
    public async Task Open_term_cannot_be_archived_directly() =>
        await Assert.ThrowsAsync<ConflictException>(async () => await _terms.ArchiveAsync((await TermAsync()).Id, default));

    [Fact]
    public async Task Archive_is_final()
    {
        var term = await TermAsync(TermStatus.Archived);

        await Assert.ThrowsAsync<ConflictException>(() => _terms.ReopenAsync(term.Id, default));
        await Assert.ThrowsAsync<ConflictException>(() => _terms.CloseAsync(term.Id, default));
    }

    [Theory]
    [InlineData(UserRoles.Admin, true)]
    [InlineData(UserRoles.Dean, true)]
    [InlineData(UserRoles.DepartmentHead, false)]
    [InlineData(UserRoles.Instructor, false)]
    [InlineData(UserRoles.Rector, false)]
    public async Task Only_admin_and_dean_manage_terms(UserRoles role, bool allowed)
    {
        var term = await TermAsync();
        _user.Roles = role;

        var close = () => _terms.CloseAsync(term.Id, default);
        if (allowed)
            await close();
        else
            await Assert.ThrowsAsync<ForbiddenException>(close);
    }

    [Fact]
    public async Task Term_with_courses_cannot_be_deleted()
    {
        var term = await TermAsync();
        await CourseWithExamAsync(term);

        await Assert.ThrowsAsync<ConflictException>(() => _terms.DeleteAsync(term.Id, default));
    }

    [Fact]
    public async Task Empty_term_can_be_deleted()
    {
        var term = await TermAsync();

        await _terms.DeleteAsync(term.Id, default);

        Assert.Empty(_db.AcademicTerms);
    }

    // ---------- Kapalı ve arşivdeki dönemde veri değişmez ----------

    [Theory]
    [InlineData(TermStatus.Closed)]
    [InlineData(TermStatus.Archived)]
    public async Task Exam_of_closed_or_archived_term_cannot_be_changed(TermStatus status)
    {
        var (_, exam) = await CourseWithExamAsync(await TermAsync(status));
        var access = new ExamAccess(_db, _scope);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => access.GetManageableAsync(exam.Id, default));
        Assert.Contains(status == TermStatus.Archived ? "arşivlendi" : "kapalı", ex.Message);
    }

    [Fact]
    public async Task Exam_of_open_term_can_be_changed()
    {
        var (_, exam) = await CourseWithExamAsync(await TermAsync());

        var loaded = await new ExamAccess(_db, _scope).GetManageableAsync(exam.Id, default);

        Assert.Equal(exam.Id, loaded.Id);
    }

    [Fact]
    public async Task Exam_cannot_be_read_for_change_after_its_term_is_closed()
    {
        var term = await TermAsync();
        var (_, exam) = await CourseWithExamAsync(term);
        var access = new ExamAccess(_db, _scope);
        await access.GetManageableAsync(exam.Id, default);

        await _terms.CloseAsync(term.Id, default);

        await Assert.ThrowsAsync<ConflictException>(() => access.GetManageableAsync(exam.Id, default));
        // Görüntüleme serbest
        Assert.Equal(exam.Id, (await access.GetVisibleAsync(exam.Id, default)).Id);
    }

    [Fact]
    public async Task Closed_term_courses_are_not_manageable_even_for_admin()
    {
        var open = await CourseWithExamAsync(await TermAsync());
        var closedTerm = await TermAsync(TermStatus.Closed, season: Term.Spring);
        var closed = new Course { Code = "BM102", Name = "Kapalı", AcademicTermId = closedTerm.Id, DepartmentId = open.Course.DepartmentId };
        _db.Courses.Add(closed);
        await _db.SaveChangesAsync();

        var manageable = await _scope.ManageableCourseIdsAsync([open.Course.Id, closed.Id], default);

        Assert.Equal([open.Course.Id], manageable);
    }

    [Fact]
    public async Task Instructor_manages_only_assigned_courses_of_open_terms()
    {
        var (course, _) = await CourseWithExamAsync(await TermAsync());
        _user.Roles = UserRoles.Instructor;
        Assert.False(await _scope.CanManageAsync(course.Id, default));

        _db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, UserId = _user.UserId!.Value });
        await _db.SaveChangesAsync();
        Assert.True(await _scope.CanManageAsync(course.Id, default));
    }

    [Fact]
    public async Task Course_cannot_be_added_to_closed_term()
    {
        var term = await TermAsync(TermStatus.Closed);
        var (course, _) = await CourseWithExamAsync(await TermAsync(season: Term.Spring));
        var service = new CourseService(_db, _user, _scope);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => service.CreateAsync(new CourseRequest
        {
            Code = "BM201", Name = "Yeni", AcademicTermId = term.Id, DepartmentId = course.DepartmentId
        }, default));
        Assert.Equal(nameof(CourseRequest.AcademicTermId), ex.Field);
    }

    [Fact]
    public async Task Weights_of_closed_term_course_cannot_be_changed()
    {
        var term = await TermAsync();
        var (course, _) = await CourseWithExamAsync(term);
        await _terms.CloseAsync(term.Id, default);
        var service = new CourseService(_db, _user, _scope);

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.SetMidtermWeightAsync(course.Id, new CourseWeightRequest { MidtermWeight = 50 }, default));
        Assert.Equal(40, _db.Courses.Single(c => c.Id == course.Id).MidtermWeight);
    }

    [Fact]
    public async Task Instructor_assignment_is_blocked_in_closed_term()
    {
        var term = await TermAsync();
        var (course, _) = await CourseWithExamAsync(term);
        await _terms.CloseAsync(term.Id, default);
        var service = new CourseService(_db, _user, _scope);

        await Assert.ThrowsAsync<ConflictException>(() => service.AddInstructorAsync(course.Id, Guid.NewGuid(), default));
    }
}
