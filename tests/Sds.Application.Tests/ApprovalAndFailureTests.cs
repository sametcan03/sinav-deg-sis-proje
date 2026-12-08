using Sds.Application.Approvals;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.OpticalTemplates;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>Onay akışları, devamsızlık/imza işaretleri ve ekrandan cevap girişi.</summary>
public class ApprovalAndFailureTests
{
    private readonly TestOrg _org = new();

    private ApprovalService Approvals => new(_org.Db, _org.Current, _org.Org, _org.Courses,
        new OpticalTemplateService(_org.Db, _org.Current));

    private CourseRequest NewCourse(string code) => new() { Code = code, Name = "Talep", AcademicTermId = _org.TechTerm.Id };

    [Fact]
    public async Task Course_request_goes_to_own_department_head_and_creates_course_on_approval()
    {
        _org.As(_org.CsTeacher);
        var request = await Approvals.RequestCourseAsync(NewCourse("REQ1"), "not", default);
        Assert.Equal("Pending", request.Status);

        _org.As(_org.EeHead);
        Assert.Empty(await Approvals.InboxAsync(true, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => Approvals.ApproveAsync(request.Id, default));

        _org.As(_org.CsHead);
        Assert.Single(await Approvals.InboxAsync(true, default));
        var approved = await Approvals.ApproveAsync(request.Id, default);
        Assert.Equal("Approved", approved.Status);
        var course = _org.Db.Courses.Single(c => c.Id == approved.ResultId);
        Assert.Equal(_org.Cs.Id, course.DepartmentId);
        Assert.Contains(_org.Db.CourseInstructors, ci => ci.CourseId == course.Id && ci.UserId == _org.CsTeacher.Id && ci.Role == CourseRole.Responsible);
        await Assert.ThrowsAsync<ConflictException>(() => Approvals.ApproveAsync(request.Id, default));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kısa")]
    public async Task Rejection_requires_a_reason(string? reason)
    {
        _org.As(_org.CsTeacher);
        var request = await Approvals.RequestCourseAsync(NewCourse("REQ2"), null, default);
        _org.As(_org.CsHead);
        await Assert.ThrowsAsync<BadRequestException>(() => Approvals.RejectAsync(request.Id, reason, default));
        var rejected = await Approvals.RejectAsync(request.Id, "Programda yok.", default);
        Assert.Equal("Rejected", rejected.Status);
        Assert.Equal("Programda yok.", rejected.RejectionReason);
    }

    [Fact]
    public async Task Optical_request_is_decided_by_the_faculty_dean()
    {
        _org.As(_org.CsTeacher);
        var body = new OpticalTemplateRequest
        {
            Name = "Talep şablonu", StudentNoStart = 1, StudentNoEnd = 10, FullNameStart = 11, FullNameEnd = 30,
            BookletStart = 31, BookletEnd = 31, AnswersStart = 32
        };
        var request = await Approvals.RequestOpticalTemplateAsync(null, body, null, default);

        _org.As(_org.CsHead);
        await Assert.ThrowsAsync<ForbiddenException>(() => Approvals.ApproveAsync(request.Id, default));
        _org.As(_org.EngDean);
        await Assert.ThrowsAsync<ForbiddenException>(() => Approvals.ApproveAsync(request.Id, default));
        _org.As(_org.TechDean);
        var approved = await Approvals.ApproveAsync(request.Id, default);
        Assert.Contains(_org.Db.OpticalTemplates, t => t.Id == approved.ResultId && t.Name == "Talep şablonu");
    }

    [Fact]
    public async Task Failure_mark_forces_lowest_letter_and_removal_restores_it()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        var student = new Student { StudentNo = "800000001", FullName = "Devamsız Öğrenci" };
        _org.Db.Students.Add(student);
        foreach (var type in new[] { ExamType.Midterm, ExamType.Final })
        {
            var exam = new Exam { CourseId = course.Id, Name = type.ToString(), Type = type, Format = ExamFormat.OpenEnded, QuestionCount = 1, MaxScore = 100 };
            _org.Db.Exams.Add(exam);
            _org.Db.ExamResults.Add(new ExamResult { ExamId = exam.Id, StudentId = student.Id, Attendance = AttendanceStatus.Present, RawScore = 90, FinalScore = 90 });
        }
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
        var terms = new TermReportService(_org.Db, _org.Scope, _org.Rules,
            new ReportService(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), new RecordingAi("{}"), _org.Rules));
        var failures = new CourseFailureService(_org.Db, _org.Scope, _org.Current);

        Assert.True((await terms.BuildAsync(course.Id, default)).Students.Single().Passed);
        var mark = await failures.MarkAsync(course.Id, new CourseFailureRequest { StudentNo = "800000001", Kind = CourseFailKind.MissingSignature }, default);
        var failed = (await terms.BuildAsync(course.Id, default)).Students.Single();
        Assert.False(failed.Passed);
        Assert.Equal("FF", failed.Letter);
        Assert.Equal("MissingSignature", failed.FailKind);
        Assert.Contains("İmza kağıdında eksik", failed.Note);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            failures.MarkAsync(course.Id, new CourseFailureRequest { StudentNo = "999" }, default));
        _org.As(_org.CsHead);
        await Assert.ThrowsAsync<ForbiddenException>(() => failures.RemoveAsync(course.Id, mark.Id, default));

        _org.As(_org.CsTeacher);
        await failures.RemoveAsync(course.Id, mark.Id, default);
        Assert.True((await terms.BuildAsync(course.Id, default)).Students.Single().Passed);
    }

    [Theory]
    [InlineData("abc", 5, "ABC--")]
    [InlineData("a b-c", 5, "A-B-C")]
    [InlineData("", 3, "---")]
    public void Manual_answers_are_normalized(string input, int count, string expected) =>
        Assert.Equal(expected, ResultService.NormalizeAnswers(input, count, 5));

    [Theory]
    [InlineData("ABCDEF", 5)] // fazla cevap
    [InlineData("ABX", 5)]    // geçersiz şık
    [InlineData("F", 5)]      // 5 seçenekte F yok
    public void Invalid_manual_answers_are_rejected(string input, int count) =>
        Assert.Throws<BadRequestException>(() => ResultService.NormalizeAnswers(input, count, 5));
}
