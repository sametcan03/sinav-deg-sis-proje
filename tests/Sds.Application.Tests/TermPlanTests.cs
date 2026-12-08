using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Grading;
using Sds.Application.Reports;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>
/// 3.1–3.2 Değerlendirme planı uçtan uca (dönem raporu üzerinden): bileşen adedi ve ağırlığı, aynı türden sınavların
/// eşit ağırlıklı ortalaması, bütünlemenin yalnızca finalin yerine geçmesi, tek finalli ve proje ağırlıklı ders,
/// final alt sınırı ve devamsızlıkta FF, varsayılan planın not kurallarından gelmesi, kapalı/arşiv dönemde
/// değiştirilememe ve eski "vize %X" derslerinin geçişten sonra aynı notu vermesi.
/// </summary>
public class TermPlanTests
{
    private readonly TestOrg _org = new();
    private readonly List<Student> _students = [];

    public TermPlanTests()
    {
        for (var i = 0; i < 4; i++)
            _students.Add(new Student { StudentNo = $"70000000{i}", FullName = $"Öğrenci {i}" });
        _org.Db.Students.AddRange(_students);
        _org.Db.SaveChanges();
    }

    private TermReportService Terms => new(_org.Db, _org.Scope, _org.Rules,
        new ReportService(_org.Db, _org.Current, _org.Access, new GradingService(_org.Db), new RecordingAi("{}"), _org.Rules));

    private Course Course(params AssessmentComponent[] plan)
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        if (plan.Length > 0)
        {
            course.AssessmentPlan = AssessmentPlan.Serialize(plan);
            course.MidtermWeight = AssessmentPlan.MidtermWeightOf(plan);
        }
        _org.Db.SaveChanges();
        return course;
    }

    private static int _day;

    /// <summary>Türe göre bir sınav ve öğrenci puanları (100 üzerinden; null = girmedi).</summary>
    private void Exam(Course course, ExamType type, params decimal?[] scores)
    {
        var exam = new Exam
        {
            CourseId = course.Id, Name = type.ToString(), Type = type, Format = ExamFormat.OpenEnded, QuestionCount = 1,
            MaxScore = 100, ExamDate = new DateOnly(2026, 10, 1).AddDays(++_day)
        };
        _org.Db.Exams.Add(exam);
        for (var i = 0; i < scores.Length; i++)
            _org.Db.ExamResults.Add(new ExamResult
            {
                ExamId = exam.Id, StudentId = _students[i].Id,
                Attendance = scores[i] is null ? AttendanceStatus.Absent : AttendanceStatus.Present,
                RawScore = scores[i], FinalScore = scores[i]
            });
        _org.Db.SaveChanges();
    }

    private async Task<TermReportDto> Report(Course course)
    {
        _org.As(_org.CsTeacher);
        return await Terms.BuildAsync(course.Id, default);
    }

    private static TermStudentDto Of(TermReportDto r, int i) => r.Students.Single(s => s.StudentNo == $"70000000{i}");

    // ---------- Ağırlık toplamı ve adet ----------

    [Theory]
    [InlineData("Midterm", 40, 1, "Final", 50, 1)]   // toplam 90
    [InlineData("Midterm", 40, 1, "Final", 70, 1)]   // toplam 110
    [InlineData("Homework", 40, 0, "Final", 60, 1)]  // adet 0
    [InlineData("Homework", 40, 11, "Final", 60, 1)] // adet 11
    [InlineData("Midterm", 40, 1, "Final", 60, 2)]   // final iki kez olmaz
    [InlineData("Makeup", 40, 1, "Final", 60, 1)]    // bütünleme plana girmez
    public void Invalid_plans_are_rejected(string t1, int w1, int n1, string t2, int w2, int n2) =>
        Assert.Throws<BadRequestException>(() => AssessmentPlan.Validate(
            [new(Enum.Parse<ExamType>(t1), w1, n1), new(Enum.Parse<ExamType>(t2), w2, n2)]));

    [Fact]
    public void Valid_plan_with_counts_round_trips_through_json()
    {
        var plan = AssessmentPlan.Validate([new(ExamType.Final, 40), new(ExamType.Midterm, 30, 2), new(ExamType.Homework, 30, 3)]);
        Assert.Equal(100, plan.Sum(p => p.Weight));
        Assert.Equal([ExamType.Midterm, ExamType.Homework, ExamType.Final], plan.Select(p => p.Type)); // gösterim sırası
        Assert.Equal(plan, AssessmentPlan.Read(AssessmentPlan.Serialize(plan), 0));
    }

    // ---------- Aynı türden birden fazla sınav ----------

    [Fact]
    public async Task Same_type_exams_are_averaged_with_equal_weight()
    {
        // Vize ×2 %30, Ödev ×3 %20, Final %50. İki vize ve yalnız iki ödev yapıldı.
        var course = Course(new(ExamType.Midterm, 30, 2), new(ExamType.Homework, 20, 3), new(ExamType.Final, 50));
        Exam(course, ExamType.Midterm, 40, 60);
        Exam(course, ExamType.Midterm, 80, null);   // 2. öğrenci 2. vizeye girmedi → 0
        Exam(course, ExamType.Homework, 90, 90);
        Exam(course, ExamType.Homework, 60, 30);
        Exam(course, ExamType.Final, 70, 70);

        var r = await Report(course);

        Assert.Equal(60m, Of(r, 0).Midterm);        // (40 + 80) / 2
        Assert.Equal(30m, Of(r, 1).Midterm);        // (60 + 0) / 2
        Assert.Equal(50m, Of(r, 0).Components!["Homework"]); // (90 + 60 + yapılmayan 0) / 3
        Assert.Equal(40m, Of(r, 1).Components!["Homework"]); // (90 + 30 + 0) / 3
        Assert.Equal(63m, Of(r, 0).Weighted);       // 18 + 10 + 35
        Assert.Equal(52m, Of(r, 1).Weighted);       // 9 + 8 + 35
        Assert.Contains(r.Warnings, w => w.Contains("Planda 3 ödev var, 2 sınav girildi"));
        Assert.Equal([new PlanItemDto("Midterm", 30, 2), new PlanItemDto("Homework", 20, 3), new PlanItemDto("Final", 50, 1)], r.Course.Plan);
    }

    [Fact]
    public async Task More_exams_than_planned_are_all_averaged()
    {
        var course = Course(new(ExamType.Quiz, 20), new(ExamType.Final, 80));
        Exam(course, ExamType.Quiz, 100);
        Exam(course, ExamType.Quiz, 50);
        Exam(course, ExamType.Final, 50);

        var r = await Report(course);

        Assert.Equal(75m, Of(r, 0).Components!["Quiz"]);
        Assert.Equal(55m, Of(r, 0).Weighted);
        Assert.Contains(r.Warnings, w => w.Contains("hepsinin eşit ağırlıklı ortalaması"));
    }

    // ---------- Bütünleme, tek final, proje ağırlıklı, FF kuralları ----------

    [Fact]
    public async Task Makeup_replaces_only_the_final()
    {
        var course = Course(new(ExamType.Midterm, 40), new(ExamType.Final, 60));
        Exam(course, ExamType.Midterm, 50, 50, 50);
        Exam(course, ExamType.Final, 30, 30, null);
        Exam(course, ExamType.Makeup, 80, null, 70);

        var r = await Report(course);

        Assert.Equal(("Makeup", 68m), (Of(r, 0).FinalUsed, Of(r, 0).Weighted)); // 20 + 48; vize değişmez
        Assert.Equal(50m, Of(r, 0).Midterm);
        Assert.Equal(("Final", "FF"), (Of(r, 1).FinalUsed, Of(r, 1).Letter));   // final 30 < 50 alt sınır
        Assert.Equal(("Makeup", 62m), (Of(r, 2).FinalUsed, Of(r, 2).Weighted)); // finale girmedi, bütünlemeyle
    }

    [Fact]
    public async Task Single_final_course()
    {
        var course = Course(new AssessmentComponent(ExamType.Final, 100));
        Exam(course, ExamType.Final, 85, null);

        var r = await Report(course);

        Assert.Equal(85m, Of(r, 0).Weighted);
        Assert.Equal((await _org.Rules.ForCourseAsync(course.Id, default)).Letter(85), Of(r, 0).Letter);
        Assert.Equal("FF", Of(r, 1).Letter);  // devamsız (finale girmedi) → FF
        Assert.NotNull(Of(r, 1).Note);
    }

    [Fact]
    public async Task Project_weighted_course()
    {
        var course = Course(new(ExamType.Project, 60), new(ExamType.Final, 40));
        Exam(course, ExamType.Project, 90, 90);
        Exam(course, ExamType.Final, 60, 40);

        var r = await Report(course);

        Assert.Equal((78m, false), (Of(r, 0).Weighted, Of(r, 0).Letter == "FF"));
        Assert.Equal("FF", Of(r, 1).Letter); // proje yüksek olsa da final alt sınırı (50) korunur
    }

    // ---------- Varsayılan plan ve dönem kilidi ----------

    [Fact]
    public async Task New_course_gets_default_plan_from_rule_set()
    {
        _org.TechRules.DefaultAssessmentPlan = AssessmentPlan.Serialize([new(ExamType.Midterm, 30), new(ExamType.Homework, 10, 2), new(ExamType.Final, 60)]);
        await _org.Db.SaveChangesAsync();
        _org.As(_org.CsHead);

        var dto = await _org.Courses.CreateAsync(new CourseRequest
            { Code = "PLN101", Name = "Planlı", AcademicTermId = _org.TechTerm.Id, DepartmentId = _org.Cs.Id }, default);

        Assert.Equal([new PlanItemDto("Midterm", 30, 1), new PlanItemDto("Homework", 10, 2), new PlanItemDto("Final", 60, 1)], dto.Plan);
        Assert.Equal(30, dto.MidtermWeight);
    }

    [Theory]
    [InlineData(TermStatus.Closed)]
    [InlineData(TermStatus.Archived)]
    public async Task Plan_cannot_change_in_closed_or_archived_term(TermStatus status)
    {
        var course = Course(new(ExamType.Midterm, 40), new(ExamType.Final, 60));
        _org.TechTerm.Status = status;
        await _org.Db.SaveChangesAsync();
        _org.As(_org.CsTeacher);

        await Assert.ThrowsAsync<ConflictException>(() => _org.Courses.SetAssessmentPlanAsync(course.Id,
            new AssessmentPlanRequest { Components = [new("Final", 100)] }, default));
        Assert.Equal(40, (await _org.Db.Courses.AsNoTracking().SingleAsync(c => c.Id == course.Id)).MidtermWeight);
    }

    [Fact]
    public async Task Only_responsible_instructor_changes_plan()
    {
        var course = Course();
        _org.Assistant(course, _org.CsTeacher2);
        _org.As(_org.CsTeacher2);
        await Assert.ThrowsAsync<ForbiddenException>(() => _org.Courses.SetAssessmentPlanAsync(course.Id,
            new AssessmentPlanRequest { Components = [new("Final", 100)] }, default));
        _org.As(_org.CsHead); // bölüm başkanı dersi yönetir ama planı sorumlu öğretim elemanı belirler
        await Assert.ThrowsAsync<ForbiddenException>(() => _org.Courses.SetAssessmentPlanAsync(course.Id,
            new AssessmentPlanRequest { Components = [new("Final", 100)] }, default));
        _org.As(_org.CsTeacher);
        var dto = await _org.Courses.SetAssessmentPlanAsync(course.Id,
            new AssessmentPlanRequest { Components = [new("Midterm", 30, 2), new("Final", 70)] }, default);
        Assert.Equal([new PlanItemDto("Midterm", 30, 2), new PlanItemDto("Final", 70, 1)], dto.Plan);
    }

    // ---------- Eski dersler: geçişten sonra aynı not ----------

    /// <summary>Plan öncesi kural (3.2'den önceki TermGrade): vize × w + (bütünleme varsa bütünleme, yoksa final) × (100 − w).</summary>
    private static (decimal Weighted, string Letter) Before(decimal? mid, decimal? fin, decimal? mak, int w, GradingPolicy p)
    {
        var counted = mak ?? fin;
        var weighted = decimal.Round(((mid ?? 0) * w + (counted ?? 0) * (100 - w)) / 100, 2);
        var letter = counted is null || counted < p.MinFinalScore ? p.Bands[^1].Letter : p.Letter(weighted);
        return (weighted, letter);
    }

    /// <summary>Migration'ın yazdığı jsonb (PostgreSQL anahtarları sıralar ve boşluk koyar).</summary>
    private static string MigratedJson(int w) => w switch
    {
        <= 0 => """[{"type": "Final", "count": 1, "weight": 100}]""",
        >= 100 => """[{"type": "Midterm", "count": 1, "weight": 100}]""",
        _ => $$"""[{"type": "Midterm", "count": 1, "weight": {{w}}}, {"type": "Final", "count": 1, "weight": {{100 - w}}}]"""
    };

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(40)]
    [InlineData(60)]
    public async Task Legacy_courses_keep_their_term_grades(int w)
    {
        var policy = new GradingPolicy();
        Assert.Equal(AssessmentPlan.Legacy(w), AssessmentPlan.Read(MigratedJson(w), w)); // SQL çıktısı = Legacy

        // Planı olmayan eski ders (migration öncesi) ile geçişte yazılan plan aynı dönem notunu vermeli.
        decimal?[] mid = [70, 80, null, 40], fin = [65, null, 80, 30], mak = [null, null, null, 75];
        var before = Course();
        before.MidtermWeight = w;
        var after = Course();
        after.MidtermWeight = w;
        after.AssessmentPlan = MigratedJson(w);
        await _org.Db.SaveChangesAsync();
        foreach (var c in new[] { before, after })
        {
            Exam(c, ExamType.Midterm, mid);
            Exam(c, ExamType.Final, fin);
            Exam(c, ExamType.Makeup, mak);
        }

        var a = await Report(before);
        var b = await Report(after);
        for (var i = 0; i < 4; i++)
        {
            var expected = Before(mid[i], fin[i], mak[i], w, policy);
            Assert.Equal(expected, (Of(a, i).Weighted, Of(a, i).Letter));
            Assert.Equal(expected, (Of(b, i).Weighted, Of(b, i).Letter));
        }
    }
}
