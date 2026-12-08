using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Grading;
using Sds.Application.OpticalTemplates;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;
using Sds.DataAccess.Seeding;
using Sds.Infrastructure.Auth;

namespace Sds.Application.Tests;

/// <summary>
/// 3.5 Cevap anahtarı ve optik şablon sürümleri: her kayıt bir sürüm, eski sürüm değişmez, eski sürüme dönülür;
/// puanlamada ve optik okumada kullanılan sürüm sınava işlenir; arşivdeki (kilitli) sınav yeni ayarlardan etkilenmez;
/// geçiş migration'ının yazdığı JSON uygulamanınkiyle aynı içerik sayılır; kurulumdaki şablonun da 1. sürümü vardır.
/// </summary>
public class VersionTests
{
    private readonly TestOrg _org = new();
    private readonly Exam _exam;
    private readonly Student _ali = new() { StudentNo = "600000001", FullName = "Ali" };

    public VersionTests()
    {
        var course = _org.Course(_org.Cs, null, _org.CsTeacher);
        _exam = new Exam
        {
            CourseId = course.Id, Name = "Vize", Type = ExamType.Midterm, Format = ExamFormat.MultipleChoice, QuestionCount = 3,
            MaxScore = 30, BookletCount = 2, DistributePointsDynamically = true, CreatedByUserId = _org.CsTeacher.Id
        };
        _org.Db.Exams.Add(_exam);
        for (var n = 1; n <= 3; n++)
            _org.Db.ExamQuestions.Add(new ExamQuestion { ExamId = _exam.Id, Number = n, MaxPoints = 10 });
        _org.Db.Students.Add(_ali);
        _org.Db.OpticalRecords.Add(new OpticalRecord
        {
            ExamId = _exam.Id, RowNumber = 1, Booklet = "A", RawAnswers = "ABC", MatchStatus = MatchStatus.AutoMatched, SuggestedStudentId = _ali.Id
        });
        _org.Db.SaveChanges();
        _org.As(_org.CsTeacher);
    }

    private GradingService Grading => new(_org.Db);
    private AnswerKeyService Keys => new(_org.Db, _org.Access, Grading, _org.Current);
    private ExamResult Result() => _org.Db.ExamResults.AsNoTracking().Single(r => r.StudentId == _ali.Id);
    private Exam ExamRow() => _org.Db.Exams.AsNoTracking().Single(e => e.Id == _exam.Id);

    private Task<AnswerKeyDto> Key(string booklet, string[] answers, List<int>? order = null) =>
        Keys.SetAsync(_exam.Id, booklet, new AnswerKeyRequest { Answers = [.. answers], QuestionOrder = order }, default);

    [Fact]
    public async Task Migrated_json_is_recognised_as_same_content()
    {
        // Geçiş migration'ının PostgreSQL'de yazdığı biçim (anahtarlar sıralı, boşluklu).
        _org.Db.VersionSnapshots.AddRange(
            new VersionSnapshot { Kind = Versioning.AnswerKey, OwnerId = _exam.Id, Label = "A", Version = 1,
                Content = """{"order": null, "answers": ["A", "B", ""]}""" },
            new VersionSnapshot { Kind = Versioning.AnswerKey, OwnerId = _exam.Id, Label = "B", Version = 1,
                Content = """{"order": [3, 2, 1], "answers": ["C", "B", "A"]}""" });
        await _org.Db.SaveChangesAsync();

        await Key("A", ["A", "B", ""]);                 // aynı içerik
        await Key("B", ["C", "B", "A"], [3, 2, 1]);     // aynı içerik, soru sırasıyla
        Assert.Equal(2, _org.Db.VersionSnapshots.Count(v => v.Kind == Versioning.AnswerKey)); // yeni sürüm açılmadı

        await Key("A", ["A", "B", "C"]);
        Assert.Equal(2, _org.Db.VersionSnapshots.Single(v => v.Label == "A" && v.Version == 2).Version);
    }

    [Fact]
    public async Task Restore_old_version_creates_new_version_and_regrades()
    {
        await Key("A", ["A", "B", "C"]);
        await Grading.GradeAsync(_exam, default);
        _exam.Status = ExamStatus.Completed;
        await _org.Db.SaveChangesAsync();
        Assert.Equal(30m, Result().RawScore);
        Assert.Equal(new Dictionary<string, int> { ["A"] = 1 }, JsonSerializer.Deserialize<Dictionary<string, int>>(ExamRow().AnswerKeyVersions!));

        await Key("A", ["A", "B", "D"]);                // yanlış düzeltme: tamamlanmışta yeniden puanlanır
        Assert.Equal(20m, Result().RawScore);
        Assert.Equal("""{"A":2}""", ExamRow().AnswerKeyVersions);

        var restored = await Keys.RestoreVersionAsync(_exam.Id, "A", 1, default);
        Assert.Equal(["A", "B", "C"], restored.Answers);
        Assert.Equal(30m, Result().RawScore);
        Assert.Equal("""{"A":3}""", ExamRow().AnswerKeyVersions);
        var versions = await Keys.VersionsAsync(_exam.Id, default);
        Assert.Equal([3, 2, 1], versions.Select(v => v.Version));
        Assert.Contains("\"D\"", versions.Single(v => v.Version == 2).Content); // eski sürüm değişmeden durur

        await Keys.DeleteAsync(_exam.Id, "A", default);
        await Assert.ThrowsAsync<BadRequestException>(() => Keys.RestoreVersionAsync(_exam.Id, "A", 4, default)); // silinme sürümü
        await Assert.ThrowsAsync<NotFoundException>(() => Keys.RestoreVersionAsync(_exam.Id, "A", 9, default));
    }

    [Fact]
    public async Task Locked_exam_is_not_affected_by_new_settings()
    {
        await Key("A", ["A", "B", "C"]);
        await Grading.GradeAsync(_exam, default);
        _exam.Status = ExamStatus.Locked;
        await _org.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => Key("A", ["D", "D", "D"]));
        await Assert.ThrowsAsync<ConflictException>(() => Keys.RestoreVersionAsync(_exam.Id, "A", 1, default));
        Assert.Equal(30m, Result().RawScore);
        Assert.Equal("""{"A":1}""", ExamRow().AnswerKeyVersions);
    }

    [Fact]
    public async Task Optical_import_records_template_version_and_used_template_layout_is_frozen()
    {
        _org.As(_org.TechDean);
        var templates = new OpticalTemplateService(_org.Db, _org.Current);
        OpticalTemplateRequest Req(string name, int answersStart) => new()
        {
            Name = name, StudentNoStart = 1, StudentNoEnd = 9, FullNameStart = 10, FullNameEnd = 20, BookletStart = 21, BookletEnd = 21,
            AnswersStart = answersStart, OptionCount = 5, BlankMarker = " ", MultipleMarker = "*"
        };
        var t = await templates.CreateAsync(Req("Form", 22), default);
        await templates.UpdateAsync(t.Id, Req("Form 2", 22), default);   // yalnız ad: v2
        var exam = await _org.Db.Exams.FirstAsync(e => e.Id == _exam.Id);
        exam.OpticalTemplateId = t.Id;
        exam.BookletCount = 1;
        _org.Db.OpticalRecords.RemoveRange(_org.Db.OpticalRecords.Where(r => r.ExamId == _exam.Id));
        await _org.Db.SaveChangesAsync();

        _org.As(_org.CsTeacher);
        var line = "600000001Ali        AABC";
        await new OpticalImportService(_org.Db, _org.Current, _org.Access, Grading)
            .ImportAsync(_exam.Id, "optik.txt", "text/plain", Encoding.UTF8.GetBytes(line + "\n"), default);
        Assert.Equal(2, ExamRow().OpticalTemplateVersion);

        exam.Status = ExamStatus.Locked;
        await _org.Db.SaveChangesAsync();
        _org.As(_org.TechDean);
        // Kilitli sınavda kullanılan şablonun alan düzeni değişmez (sınavın optiği farklı okunurdu); ad değişebilir (v3).
        await Assert.ThrowsAsync<ConflictException>(() => templates.UpdateAsync(t.Id, Req("Form 2", 23), default));
        await templates.UpdateAsync(t.Id, Req("Form 3", 22), default);
        Assert.Equal([3, 2, 1], (await templates.VersionsAsync(t.Id, default)).Select(v => v.Version));
        Assert.Equal(2, ExamRow().OpticalTemplateVersion); // sınavın okunduğu sürüm değişmez
    }

    [Fact]
    public async Task Default_template_created_at_setup_has_first_version()
    {
        var name = Guid.NewGuid().ToString();
        await using var sp = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(name))
            .AddScoped<IAppDbContext>(s => s.GetRequiredService<AppDbContext>())
            .AddSingleton<IPasswordHasher, BcryptPasswordHasher>()
            .BuildServiceProvider();
        await DbSeeder.SeedDefaultTemplateAsync(sp);

        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = await db.OpticalTemplates.SingleAsync();
        var versions = await Versioning.ListAsync(db, Versioning.OpticalTemplate, template.Id, default);
        Assert.Equal((1, "Sistem"), (versions.Single().Version, versions.Single().CreatedBy));
        Assert.Contains("Standart Optik Form", versions.Single().Content);
    }
}
