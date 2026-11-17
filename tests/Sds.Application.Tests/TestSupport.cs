using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;

namespace Sds.Application.Tests;

public class FakeCurrentUser : ICurrentUser
{
    public Guid? UserId { get; set; } = Guid.NewGuid();
    public string? Email => "test@test.local";
    public string? FullName => "Test";
    public UserRoles Roles { get; set; } = UserRoles.Dean;
    public bool MustChangePassword => false;
    public string? IpAddress => null;
}

public static class TestDb
{
    /// <summary>Her çağrıda boş, bellek içi bir veritabanı.</summary>
    public static AppDbContext Create() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);
}

/// <summary>
/// İki fakülteli örnek kurum: Teknoloji (Bilgisayar, Elektrik) ve Mühendislik (Makine). Her birinde Dekanlık,
/// bölüm başkanları ve öğretim elemanları vardır. <see cref="As"/> isteği yapan kullanıcıyı değiştirir;
/// servisler her çağrıda yeni kapsamla oluşturulur.
/// </summary>
public class TestOrg
{
    public AppDbContext Db { get; } = TestDb.Create();
    public FakeCurrentUser Current { get; } = new();

    public Faculty Tech { get; } = new() { Name = "Teknoloji" };
    public Faculty Eng { get; } = new() { Name = "Mühendislik" };
    public Department Cs { get; }
    public Department Ee { get; }
    public Department Me { get; }

    public User TechDean { get; }
    public User CsHead { get; }
    public User EeHead { get; }
    public User CsTeacher { get; }
    public User CsTeacher2 { get; }
    public User EeTeacher { get; }
    public User EngDean { get; }
    public User MeTeacher { get; }

    public AcademicTerm TechTerm { get; }
    public AcademicTerm EngTerm { get; }
    public GradingRuleSet TechRules { get; }
    public GradingRuleSet EngRules { get; }

    public TestOrg()
    {
        Cs = new Department { Name = "Bilgisayar", FacultyId = Tech.Id, Faculty = Tech };
        Ee = new Department { Name = "Elektrik", FacultyId = Tech.Id, Faculty = Tech };
        Me = new Department { Name = "Makine", FacultyId = Eng.Id, Faculty = Eng };
        TechDean = Person("dekan", UserRoles.Dean | UserRoles.Instructor, Cs);
        CsHead = Person("bb.bil", UserRoles.DepartmentHead | UserRoles.Instructor, Cs);
        EeHead = Person("bb.elk", UserRoles.DepartmentHead | UserRoles.Instructor, Ee);
        CsTeacher = Person("hoca.bil", UserRoles.Instructor, Cs);
        CsTeacher2 = Person("hoca2.bil", UserRoles.Instructor, Cs);
        EeTeacher = Person("hoca.elk", UserRoles.Instructor, Ee);
        EngDean = Person("dekan.muh", UserRoles.Dean, Me);
        MeTeacher = Person("hoca.mak", UserRoles.Instructor, Me);
        TechRules = Rules1(Tech);
        EngRules = Rules1(Eng);
        TechTerm = new AcademicTerm { FacultyId = Tech.Id, Year = "2026-2027", Season = Term.Fall, GradingRuleSetId = TechRules.Id };
        EngTerm = new AcademicTerm { FacultyId = Eng.Id, Year = "2026-2027", Season = Term.Fall, GradingRuleSetId = EngRules.Id };

        Db.AddRange(Tech, Eng, Cs, Ee, Me, TechDean, CsHead, EeHead, CsTeacher, CsTeacher2, EeTeacher, EngDean, MeTeacher,
            TechRules, EngRules, TechTerm, EngTerm);
        Db.SaveChanges();
        As(TechDean);
    }

    /// <summary>Fakültenin varsayılan kurallarla 1. sürümü.</summary>
    private static GradingRuleSet Rules1(Faculty faculty)
    {
        var set = new GradingRuleSet { FacultyId = faculty.Id, Version = 1, Note = "İlk sürüm" };
        new Application.Grading.GradingPolicy().WriteTo(set);
        return set;
    }

    private static User Person(string name, UserRoles roles, Department department) => new()
    {
        Email = $"{name}@test.local", FullName = name, Roles = roles,
        DepartmentId = department.Id, Department = department, PasswordHash = "x"
    };

    public TestOrg As(User user)
    {
        Current.UserId = user.Id;
        Current.Roles = user.Roles;
        return this;
    }

    public OrgScope Org => new(Db, Current);
    public CourseScope Scope => new(Db, Current, Org);
    public Application.Grading.GradingRulesService Rules => new(Db, Current, Org, new Application.Grading.GradingPolicy());
    public CourseService Courses => new(Db, Current, Scope, Org, Rules);
    public ExamAccess Access => new(Db, Scope, Org);

    /// <summary>Doğrudan veritabanına ders (ve isteğe bağlı sınav) ekler.</summary>
    public Course Course(Department department, AcademicTerm? term = null, params User[] instructors)
    {
        var course = new Course
        {
            Code = "D" + Guid.NewGuid().ToString("N")[..6], Name = "Ders",
            DepartmentId = department.Id, AcademicTermId = (term ?? (department.FacultyId == Tech.Id ? TechTerm : EngTerm)).Id
        };
        Db.Courses.Add(course);
        foreach (var i in instructors)
            Db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, UserId = i.Id });
        Db.SaveChanges();
        return course;
    }

    /// <summary>Derse yardımcı öğretim elemanı ekler (doğrudan veritabanına).</summary>
    public void Assistant(Course course, User user)
    {
        Db.CourseInstructors.Add(new CourseInstructor { CourseId = course.Id, UserId = user.Id, Role = CourseRole.Assistant });
        Db.SaveChanges();
    }

    public Exam Exam(Course course)
    {
        var exam = new Exam { CourseId = course.Id, Name = "Vize" };
        Db.Exams.Add(exam);
        Db.SaveChanges();
        return exam;
    }
}
