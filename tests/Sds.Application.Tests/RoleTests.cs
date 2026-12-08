using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Organization;
using Sds.Application.Users;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 1.3 Rol düzeni (yönerge §2): Dekanlık Yönetimi fakültesinde, Bölüm Başkanlığı bölümünde, öğretim elemanı
/// atandığı derste yetkilidir. Kabul kriteri 1: öğretim elemanı başkasının dersine, bölüm başkanı başka bölüme erişemez.
/// </summary>
public class RoleTests
{
    private readonly TestOrg _org = new();

    private class PlainHasher : IPasswordHasher
    {
        public string Hash(string password) => "h:" + password;
        public bool Verify(string password, string hash) => hash == "h:" + password;
        public string DummyHash => "h:";
    }

    private UserService Users => new(_org.Db, new PlainHasher(), _org.Current, _org.Org);
    private DepartmentService Departments => new(_org.Db, _org.Org);

    private async Task<List<Guid>> VisibleAsync() =>
        (await _org.Scope.VisibleCoursesAsync(default)).Select(c => c.Id).ToList();

    // ---------- Görme kapsamı (kabul kriteri 1) ----------

    [Fact]
    public async Task Each_role_sees_only_its_scope()
    {
        var csMine = _org.Course(_org.Cs, null, _org.CsTeacher);
        var csOther = _org.Course(_org.Cs, null, _org.CsTeacher2);
        var ee = _org.Course(_org.Ee, null, _org.EeTeacher);
        var me = _org.Course(_org.Me, null, _org.MeTeacher);

        _org.As(_org.CsTeacher);
        Assert.Equal([csMine.Id], await VisibleAsync());

        _org.As(_org.CsHead);
        Assert.Equal(new[] { csMine.Id, csOther.Id }.Order(), (await VisibleAsync()).Order());
        Assert.DoesNotContain(ee.Id, await VisibleAsync());

        _org.As(_org.TechDean);
        Assert.Equal(new[] { csMine.Id, csOther.Id, ee.Id }.Order(), (await VisibleAsync()).Order());

        _org.As(_org.EngDean);
        Assert.Equal([me.Id], await VisibleAsync());
    }

    [Fact]
    public async Task Instructor_cannot_reach_another_instructors_exam()
    {
        var exam = _org.Exam(_org.Course(_org.Cs, null, _org.CsTeacher2));
        _org.As(_org.CsTeacher);

        await Assert.ThrowsAsync<NotFoundException>(() => _org.Access.GetVisibleAsync(exam.Id, default));
        await Assert.ThrowsAsync<NotFoundException>(() => _org.Access.GetManageableAsync(exam.Id, default));
    }

    [Fact]
    public async Task Department_head_cannot_reach_another_department()
    {
        var exam = _org.Exam(_org.Course(_org.Ee, null, _org.EeTeacher));
        _org.As(_org.CsHead);

        await Assert.ThrowsAsync<NotFoundException>(() => _org.Access.GetVisibleAsync(exam.Id, default));
        await Assert.ThrowsAsync<NotFoundException>(() => _org.Courses.GetAsync(exam.CourseId, default));
    }

    [Fact]
    public async Task Head_and_dean_see_exams_but_only_assigned_instructor_changes_them()
    {
        var exam = _org.Exam(_org.Course(_org.Cs, null, _org.CsTeacher));

        foreach (var user in new[] { _org.CsHead, _org.TechDean })
        {
            _org.As(user);
            Assert.Equal(exam.Id, (await _org.Access.GetVisibleAsync(exam.Id, default)).Id);
            await Assert.ThrowsAsync<ForbiddenException>(() => _org.Access.GetManageableAsync(exam.Id, default));
        }

        _org.As(_org.CsTeacher);
        Assert.Equal(exam.Id, (await _org.Access.GetManageableAsync(exam.Id, default)).Id);
    }

    [Fact]
    public async Task Only_faculty_dean_unlocks_exams()
    {
        var exam = _org.Exam(_org.Course(_org.Cs, null, _org.CsTeacher));

        _org.As(_org.CsTeacher);
        await Assert.ThrowsAsync<ForbiddenException>(() => _org.Access.GetForDeanAsync(exam.Id, default));
        _org.As(_org.EngDean);
        await Assert.ThrowsAsync<NotFoundException>(() => _org.Access.GetForDeanAsync(exam.Id, default));
        _org.As(_org.TechDean);
        Assert.Equal(exam.Id, (await _org.Access.GetForDeanAsync(exam.Id, default)).Id);
    }

    // ---------- Ders tanımlama: Bölüm Başkanlığı ----------

    private CourseRequest NewCourse(Department d) => new()
    {
        Code = "BM" + Random.Shared.Next(100, 999), Name = "Yeni ders", DepartmentId = d.Id,
        AcademicTermId = (d.FacultyId == _org.Tech.Id ? _org.TechTerm : _org.EngTerm).Id
    };

    [Fact]
    public async Task Head_defines_courses_only_in_own_department()
    {
        _org.As(_org.CsHead);
        var created = await _org.Courses.CreateAsync(NewCourse(_org.Cs), default);
        Assert.Equal(_org.Cs.Id, created.DepartmentId);

        await Assert.ThrowsAsync<ForbiddenException>(() => _org.Courses.CreateAsync(NewCourse(_org.Ee), default));
    }

    [Fact]
    public async Task Dean_and_instructor_do_not_define_courses()
    {
        foreach (var user in new[] { _org.TechDean, _org.CsTeacher })
        {
            _org.As(user);
            await Assert.ThrowsAsync<ForbiddenException>(() => _org.Courses.CreateAsync(NewCourse(_org.Cs), default));
        }
    }

    [Fact]
    public async Task Head_cannot_move_course_to_another_department()
    {
        var course = _org.Course(_org.Cs);
        _org.As(_org.CsHead);
        var request = NewCourse(_org.Ee);

        await Assert.ThrowsAsync<ForbiddenException>(() => _org.Courses.UpdateAsync(course.Id, request, default));
    }

    [Fact]
    public async Task Head_assigns_instructors_from_own_faculty()
    {
        var course = _org.Course(_org.Cs);
        _org.As(_org.CsHead);

        await _org.Courses.AddInstructorAsync(course.Id, _org.CsTeacher.Id, default);
        await _org.Courses.AddInstructorAsync(course.Id, _org.EeTeacher.Id, default);
        await Assert.ThrowsAsync<BadRequestException>(() => _org.Courses.AddInstructorAsync(course.Id, _org.MeTeacher.Id, default));
        await Assert.ThrowsAsync<ConflictException>(() => _org.Courses.AddInstructorAsync(course.Id, _org.CsTeacher.Id, default));

        var candidates = await _org.Courses.AssignableInstructorsAsync(course.Id, default);
        Assert.DoesNotContain(candidates, c => c.Id == _org.CsTeacher.Id || c.Id == _org.MeTeacher.Id);
        Assert.Contains(candidates, c => c.Id == _org.CsTeacher2.Id);

        await _org.Courses.RemoveInstructorAsync(course.Id, _org.EeTeacher.Id, default);
        Assert.Single(_org.Db.CourseInstructors.Where(ci => ci.CourseId == course.Id));
    }

    [Fact]
    public async Task Other_head_cannot_assign_instructors()
    {
        var course = _org.Course(_org.Cs);
        _org.As(_org.EeHead);

        await Assert.ThrowsAsync<NotFoundException>(() => _org.Courses.AddInstructorAsync(course.Id, _org.EeTeacher.Id, default));
        Assert.Empty(await _org.Courses.AssignableInstructorsAsync(course.Id, default));
    }

    // ---------- Hesaplar ----------

    private static CreateUserRequest NewUser(Department d, params UserRoles[] roles) => new()
    {
        Email = $"yeni{Guid.NewGuid():N}@test.local", FullName = "Yeni", DepartmentId = d.Id,
        Roles = roles.Select(r => r.ToString()).ToArray()
    };

    [Fact]
    public async Task Dean_creates_accounts_and_appoints_department_heads_in_own_faculty()
    {
        var head = await Users.CreateAsync(NewUser(_org.Ee, UserRoles.Instructor, UserRoles.DepartmentHead), default);
        Assert.Contains("DepartmentHead", head.User.Roles);
        Assert.False(string.IsNullOrEmpty(head.TemporaryPassword));

        await Assert.ThrowsAsync<ForbiddenException>(() => Users.CreateAsync(NewUser(_org.Me, UserRoles.Instructor), default));
    }

    [Fact]
    public async Task Head_creates_only_instructors_in_own_department()
    {
        _org.As(_org.CsHead);

        await Users.CreateAsync(NewUser(_org.Cs, UserRoles.Instructor), default);
        await Assert.ThrowsAsync<ForbiddenException>(() => Users.CreateAsync(NewUser(_org.Cs, UserRoles.DepartmentHead), default));
        await Assert.ThrowsAsync<ForbiddenException>(() => Users.CreateAsync(NewUser(_org.Cs, UserRoles.Dean), default));
        await Assert.ThrowsAsync<ForbiddenException>(() => Users.CreateAsync(NewUser(_org.Ee, UserRoles.Instructor), default));
    }

    [Fact]
    public async Task Head_lists_and_resets_only_instructor_accounts_of_own_department()
    {
        _org.As(_org.CsHead);

        var listed = (await Users.ListAsync(null, default)).Select(u => u.Id).ToList();
        Assert.Equal(new[] { _org.CsTeacher.Id, _org.CsTeacher2.Id }.Order(), listed.Order());

        Assert.NotEmpty((await Users.ResetPasswordAsync(_org.CsTeacher.Id, default)).TemporaryPassword);
        await Assert.ThrowsAsync<NotFoundException>(() => Users.ResetPasswordAsync(_org.TechDean.Id, default));
        await Assert.ThrowsAsync<NotFoundException>(() => Users.ResetPasswordAsync(_org.EeTeacher.Id, default));
    }

    [Fact]
    public async Task Head_cannot_promote_an_instructor()
    {
        _org.As(_org.CsHead);

        await Assert.ThrowsAsync<ForbiddenException>(() => Users.UpdateAsync(_org.CsTeacher.Id, new UpdateUserRequest
        {
            FullName = "x", DepartmentId = _org.Cs.Id, IsActive = true, Roles = ["Instructor", "DepartmentHead"]
        }, default));
    }

    [Fact]
    public async Task Dean_lists_whole_faculty_but_not_others()
    {
        var listed = (await Users.ListAsync(null, default)).Select(u => u.Id).ToHashSet();

        Assert.Contains(_org.EeHead.Id, listed);
        Assert.Contains(_org.CsTeacher.Id, listed);
        Assert.DoesNotContain(_org.MeTeacher.Id, listed);
        Assert.DoesNotContain(_org.EngDean.Id, listed);
    }

    [Fact]
    public async Task Last_dean_of_faculty_cannot_lose_the_role()
    {
        _org.As(_org.EngDean);
        var self = new UpdateUserRequest { FullName = "x", DepartmentId = _org.Me.Id, IsActive = true, Roles = ["Instructor"] };

        await Assert.ThrowsAsync<BadRequestException>(() => Users.UpdateAsync(_org.EngDean.Id, self, default));
    }

    [Fact]
    public async Task Instructor_cannot_manage_accounts()
    {
        _org.As(_org.CsTeacher);

        await Assert.ThrowsAsync<ForbiddenException>(() => Users.ListAsync(null, default));
    }

    // ---------- Bölümler ve fakülte ----------

    [Fact]
    public async Task Dean_defines_departments_only_in_own_faculty()
    {
        var created = await Departments.CreateAsync(new DepartmentRequest { FacultyId = _org.Tech.Id, Name = "Mekatronik" }, default);
        Assert.Equal(_org.Tech.Id, created.FacultyId);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            Departments.CreateAsync(new DepartmentRequest { FacultyId = _org.Eng.Id, Name = "Kimya" }, default));

        _org.As(_org.CsHead);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            Departments.CreateAsync(new DepartmentRequest { FacultyId = _org.Tech.Id, Name = "Yazılım" }, default));
    }

    [Fact]
    public async Task Dean_renames_only_own_faculty()
    {
        var faculties = new FacultyService(_org.Db, _org.Org);

        await faculties.UpdateAsync(_org.Tech.Id, new FacultyRequest { Name = "Teknoloji Fakültesi" }, default);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            faculties.UpdateAsync(_org.Eng.Id, new FacultyRequest { Name = "x" }, default));
        // Listede yalnız kendi fakültesi düzenlenebilir işaretlenir (düzenle düğmesi yalnız onda).
        var list = await faculties.ListAsync(default);
        Assert.Equal([_org.Tech.Id], list.Where(f => f.IsMine).Select(f => f.Id));
        Assert.Contains(list, f => f.Id == _org.Eng.Id && !f.IsMine);
    }

    [Fact]
    public void Removed_roles_are_rejected()
    {
        Assert.False(Enum.TryParse<UserRoles>("Admin", out _));
        Assert.False(Enum.TryParse<UserRoles>("Rector", out _));
    }
}

public class PasswordResetScopeTests
{
    private readonly TestOrg _org = new();

    private class PlainHasher : IPasswordHasher
    {
        public string Hash(string password) => "h:" + password;
        public bool Verify(string password, string hash) => hash == "h:" + password;
        public string DummyHash => "h:";
    }

    private PasswordResetRequestService Resets
    {
        get
        {
            var users = new UserService(_org.Db, new PlainHasher(), _org.Current, _org.Org);
            return new PasswordResetRequestService(_org.Db, _org.Current, users);
        }
    }

    private PasswordResetRequest Request(User user)
    {
        var r = new PasswordResetRequest { UserId = user.Id };
        _org.Db.PasswordResetRequests.Add(r);
        _org.Db.SaveChanges();
        _org.Db.ChangeTracker.Clear();
        return r;
    }

    [Fact]
    public async Task Approve_marks_request_approved_and_issues_password()
    {
        var r = Request(_org.CsTeacher);

        var result = await Resets.ApproveAsync(r.Id, default);

        Assert.Equal("Approved", result.Request.Status);
        Assert.NotEmpty(result.TemporaryPassword);
    }

    [Fact]
    public async Task Reject_is_saved()
    {
        var r = Request(_org.CsTeacher);

        Assert.Equal("Rejected", (await Resets.RejectAsync(r.Id, default)).Status);
        _org.Db.ChangeTracker.Clear();
        Assert.Equal(ResetRequestStatus.Rejected, _org.Db.PasswordResetRequests.Single(x => x.Id == r.Id).Status);
    }

    [Fact]
    public async Task Head_sees_only_requests_of_own_instructors()
    {
        Request(_org.CsTeacher);
        Request(_org.EeTeacher);
        Request(_org.TechDean);
        _org.As(_org.CsHead);

        var list = await Resets.ListAsync(null, default);

        Assert.Equal([_org.CsTeacher.Id], list.Select(x => x.UserId));
        Assert.Equal(1, await Resets.PendingCountAsync(default));
    }
}
