using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Outcomes;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 1.4 Yardımcı öğretim elemanı (yönerge §2; kabul kriteri 2): sorumlu öğretim elemanı yardımcı atar ve kaldırır;
/// yardımcı sınav işlerini yapar, başka yardımcı atayamaz ve ders ayarlarını değiştiremez.
/// </summary>
public class AssistantTests
{
    private readonly TestOrg _org = new();

    private class NoExtractor : IDocumentTextExtractor
    {
        public ExtractedDocument Extract(string fileName, byte[] data) => new("", "text/plain");
    }

    private OutcomeService Outcomes => new(_org.Db, _org.Scope, new NoExtractor());

    private (Core.Entities.Course Course, Core.Entities.Exam Exam) CourseWithResponsible()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        return (course, _org.Exam(course));
    }

    [Fact]
    public async Task Responsible_assigns_assistant_who_then_manages_exams()
    {
        var (course, exam) = CourseWithResponsible();
        _org.As(_org.CsTeacher2);
        await Assert.ThrowsAsync<NotFoundException>(() => _org.Access.GetManageableAsync(exam.Id, default));

        _org.As(_org.CsTeacher);
        var dto = await _org.Courses.AddAssistantAsync(course.Id, _org.CsTeacher2.Id, default);
        Assert.Contains(dto.Instructors, i => i.UserId == _org.CsTeacher2.Id && i.Role == "Assistant");

        _org.As(_org.CsTeacher2);
        Assert.Equal(exam.Id, (await _org.Access.GetManageableAsync(exam.Id, default)).Id);
        Assert.True(await _org.Scope.CanManageAsync(course.Id, default));
    }

    [Fact]
    public async Task Assistant_from_another_department_of_the_faculty_is_allowed_but_not_from_another_faculty()
    {
        var (course, _) = CourseWithResponsible();
        _org.As(_org.CsTeacher);

        await _org.Courses.AddAssistantAsync(course.Id, _org.EeTeacher.Id, default);
        await Assert.ThrowsAsync<BadRequestException>(() => _org.Courses.AddAssistantAsync(course.Id, _org.MeTeacher.Id, default));
    }

    [Fact]
    public async Task Assistant_cannot_assign_another_assistant()
    {
        var (course, _) = CourseWithResponsible();
        _org.Assistant(course, _org.CsTeacher2);
        _org.As(_org.CsTeacher2);

        await Assert.ThrowsAsync<ForbiddenException>(() => _org.Courses.AddAssistantAsync(course.Id, _org.EeTeacher.Id, default));
        Assert.Empty(await _org.Courses.AssignableInstructorsAsync(course.Id, default));
    }

    [Fact]
    public async Task Assistant_cannot_change_course_settings()
    {
        var (course, _) = CourseWithResponsible();
        _org.Assistant(course, _org.CsTeacher2);
        _org.As(_org.CsTeacher2);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            _org.Courses.SetMidtermWeightAsync(course.Id, new CourseWeightRequest { MidtermWeight = 30 }, default));
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            Outcomes.CreateAsync(course.Id, new LearningOutcomeRequest { Description = "Yeni çıktı" }, default));

        _org.As(_org.CsTeacher);
        await _org.Courses.SetMidtermWeightAsync(course.Id, new CourseWeightRequest { MidtermWeight = 30 }, default);
        await Outcomes.CreateAsync(course.Id, new LearningOutcomeRequest { Description = "Yeni çıktı" }, default);
    }

    [Fact]
    public async Task Removing_assistant_revokes_access()
    {
        var (course, exam) = CourseWithResponsible();
        _org.Assistant(course, _org.CsTeacher2);

        _org.As(_org.CsTeacher);
        await _org.Courses.RemoveAssistantAsync(course.Id, _org.CsTeacher2.Id, default);

        _org.As(_org.CsTeacher2);
        await Assert.ThrowsAsync<NotFoundException>(() => _org.Access.GetVisibleAsync(exam.Id, default));
    }

    [Fact]
    public async Task Responsible_cannot_remove_another_responsible_but_head_can()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher, _org.CsTeacher2);
        _org.As(_org.CsTeacher);

        await Assert.ThrowsAsync<NotFoundException>(() => _org.Courses.RemoveAssistantAsync(course.Id, _org.CsTeacher2.Id, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => _org.Courses.RemoveInstructorAsync(course.Id, _org.CsTeacher2.Id, default));

        _org.As(_org.CsHead);
        await _org.Courses.RemoveInstructorAsync(course.Id, _org.CsTeacher2.Id, default);
    }

    [Fact]
    public async Task Head_assigns_with_role_and_removes_assistant()
    {
        var course = _org.Course(_org.Cs);
        _org.As(_org.CsHead);

        await _org.Courses.AddInstructorAsync(course.Id, _org.CsTeacher.Id, default);
        var dto = await _org.Courses.AddInstructorAsync(course.Id, _org.CsTeacher2.Id, default, CourseRole.Assistant);
        Assert.Equal("Responsible", dto.Instructors.Single(i => i.UserId == _org.CsTeacher.Id).Role);
        Assert.Equal("Assistant", dto.Instructors.Single(i => i.UserId == _org.CsTeacher2.Id).Role);

        dto = await _org.Courses.RemoveAssistantAsync(course.Id, _org.CsTeacher2.Id, default);
        Assert.DoesNotContain(dto.Instructors, i => i.UserId == _org.CsTeacher2.Id);
    }

    [Fact]
    public async Task Other_instructor_cannot_assign_assistants()
    {
        var (course, _) = CourseWithResponsible();
        _org.As(_org.EeTeacher);

        await Assert.ThrowsAsync<NotFoundException>(() => _org.Courses.AddAssistantAsync(course.Id, _org.EeTeacher.Id, default));
    }

    [Fact]
    public async Task Assistant_assignment_is_blocked_in_closed_term()
    {
        var term = new Core.Entities.AcademicTerm { FacultyId = _org.Tech.Id, Year = "2025-2026", Season = Term.Spring, Status = TermStatus.Closed };
        _org.Db.AcademicTerms.Add(term);
        _org.Db.SaveChanges();
        var course = _org.Course(_org.Cs, term, _org.CsTeacher);
        _org.As(_org.CsTeacher);

        await Assert.ThrowsAsync<ConflictException>(() => _org.Courses.AddAssistantAsync(course.Id, _org.CsTeacher2.Id, default));
    }
}

/// <summary>3.1 Sınav bileşenleri.</summary>
public class ExamComponentTests
{
    [Theory]
    [InlineData(ExamType.Project)]
    [InlineData(ExamType.Homework)]
    [InlineData(ExamType.Practice)]
    [InlineData(ExamType.Quiz)]
    public void Other_components_are_not_blocked_by_exam_order(ExamType type) =>
        Assert.Null(Exams.ExamService.OrderBlocker(type, []));

    [Fact]
    public void Final_still_needs_midterm() =>
        Assert.NotNull(Exams.ExamService.OrderBlocker(ExamType.Final, []));
}
