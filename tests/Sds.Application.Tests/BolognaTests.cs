using Sds.Application.Abstractions;
using Sds.Application.Bologna;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Tests;

/// <summary>2.1–2.2 Bologna aktarımı. Kabul kriteri 3: Bologna değişiklikleri eski kayıtları bozmaz.</summary>
public class BolognaTests
{
    private readonly TestOrg _org = new();

    /// <summary>Dosyayı okumak yerine verilen satırları döner.</summary>
    private class RowsReader(List<string[]> rows) : ISpreadsheetReader
    {
        public IReadOnlyList<IReadOnlyList<string>> ReadRows(string fileName, byte[] data) => rows;
    }

    private static readonly string[] Header = ["Ders Kodu", "Ders Adı", "Yarıyıl", "Kredi", "AKTS", "ÖÇ No", "Öğrenme Çıktısı"];

    private BolognaImportService Service(params string[][] rows) =>
        new(_org.Db, _org.Org, new RowsReader([Header, .. rows]), _org.Rules);

    private static readonly string[][] Sample =
    [
        ["BM203", "Ayrık Matematik", "3", "3", "5", "1", "Önerme mantığını kavrar."],
        ["BM203", "", "", "", "", "2", "Küme işlemlerini uygular."],
        ["BM205", "Veri Yapıları", "3", "3", "5,5", "1", "Bağlı listeleri uygular."]
    ];

    private Task<BolognaPreviewDto> PreviewAsync(BolognaImportService s, AcademicTerm? term = null) =>
        s.PreviewAsync(_org.Cs.Id, (term ?? _org.TechTerm).Id, "b.xlsx", [1], default);

    private Task<BolognaApplyResultDto> ApplyAsync(BolognaImportService s) =>
        s.ApplyAsync(_org.Cs.Id, _org.TechTerm.Id, "b.xlsx", [1], default);

    public BolognaTests() => _org.As(_org.CsHead);

    [Fact]
    public async Task Preview_lists_new_courses_and_saves_nothing()
    {
        var preview = await PreviewAsync(Service(Sample));

        Assert.Equal(2, preview.NewCount);
        Assert.Equal(["Added", "Added"], preview.Courses.Single(c => c.Code == "BM203").Outcomes.Select(o => o.Kind));
        Assert.Empty(_org.Db.Courses);
    }

    [Fact]
    public async Task Apply_creates_courses_with_credits_and_outcomes()
    {
        var result = await ApplyAsync(Service(Sample));

        Assert.Equal(2, result.CoursesCreated);
        Assert.Equal(3, result.OutcomesAdded);
        var course = _org.Db.Courses.Single(c => c.Code == "BM205");
        Assert.Equal(3, course.Semester);
        Assert.Equal(5.5m, course.Ects);
        Assert.Equal(_org.TechTerm.Id, course.AcademicTermId);
        Assert.All(_org.Db.LearningOutcomes, o => Assert.Equal(OutcomeSource.Bologna, o.Source));
    }

    [Fact]
    public async Task Reapplying_the_same_file_changes_nothing()
    {
        await ApplyAsync(Service(Sample));

        var preview = await PreviewAsync(Service(Sample));

        Assert.False(preview.HasChanges);
        Assert.All(preview.Courses, c => Assert.Equal("Same", c.Status));
    }

    [Fact]
    public async Task Changes_do_not_break_existing_records()
    {
        await ApplyAsync(Service(Sample));
        // ÖÇ1 bir soruya bağlı (geçmiş sınav), ÖÇ2 bağlı değil.
        var course = _org.Db.Courses.Single(c => c.Code == "BM203");
        var oc1 = _org.Db.LearningOutcomes.Single(o => o.CourseId == course.Id && o.Number == 1);
        var exam = _org.Exam(course);
        var question = new ExamQuestion { ExamId = exam.Id, Number = 1, MaxPoints = 10 };
        _org.Db.ExamQuestions.Add(question);
        _org.Db.QuestionOutcomes.Add(new QuestionOutcome { ExamQuestionId = question.Id, LearningOutcomeId = oc1.Id });
        _org.Db.SaveChanges();

        string[][] changed =
        [
            ["BM203", "Ayrık Matematik ve Mantık", "3", "3", "6", "1", "Önerme mantığını ve ispat yöntemlerini kavrar."],
            ["BM203", "", "", "", "", "3", "Çizgeleri tanır."]
        ];
        var preview = await PreviewAsync(Service(changed));
        var bm203 = preview.Courses.Single(c => c.Code == "BM203");
        Assert.Equal("Changed", bm203.Status);
        Assert.Contains("Ad: Ayrık Matematik → Ayrık Matematik ve Mantık", bm203.FieldChanges);
        Assert.Equal("Versioned", bm203.Outcomes.Single(o => o.Number == 1).Kind); // soruya bağlı: yeni sürüm
        Assert.Equal("Removed", bm203.Outcomes.Single(o => o.Number == 2).Kind); // Bologna'da yok: silinmez
        Assert.Equal("Added", bm203.Outcomes.Single(o => o.Number == 3).Kind);

        var result = await ApplyAsync(Service(changed));

        Assert.Equal(1, result.OutcomesVersioned);
        _org.Db.ChangeTracker.Clear();
        // Eski sürüm eski sınava bağlı ve metni değişmedi; güncel sürüm yeni metinle.
        var old = _org.Db.LearningOutcomes.Single(o => o.Id == oc1.Id);
        Assert.Equal("Önerme mantığını kavrar.", old.Description);
        Assert.NotNull(old.ReplacedById);
        var current = _org.Db.LearningOutcomes.Where(o => o.CourseId == course.Id && o.ReplacedById == null).ToDictionary(o => o.Number);
        Assert.Equal("Önerme mantığını ve ispat yöntemlerini kavrar.", current[1].Description);
        Assert.Equal(2, current[1].Version);
        Assert.True(current.ContainsKey(2));
        Assert.True(current.ContainsKey(3));
        Assert.Equal("Ayrık Matematik ve Mantık", _org.Db.Courses.Single(c => c.Id == course.Id).Name);
        Assert.Equal(oc1.Id, _org.Db.QuestionOutcomes.Single().LearningOutcomeId);
    }

    [Fact]
    public async Task Only_department_head_imports()
    {
        foreach (var user in new[] { _org.TechDean, _org.CsTeacher, _org.EeHead })
        {
            _org.As(user);
            await Assert.ThrowsAsync<ForbiddenException>(() => PreviewAsync(Service(Sample)));
        }
    }

    [Fact]
    public async Task Closed_term_is_rejected()
    {
        var closed = new AcademicTerm
        {
            FacultyId = _org.Tech.Id, Year = "2025-2026", Season = Term.Spring, Status = TermStatus.Closed,
            GradingRuleSetId = _org.TechRules.Id
        };
        _org.Db.AcademicTerms.Add(closed);
        _org.Db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => PreviewAsync(Service(Sample), closed));
    }

    [Fact]
    public async Task Rows_without_code_are_reported()
    {
        var preview = await PreviewAsync(Service([.. Sample, ["", "Kodsuz", "", "", "", "1", "x"]]));

        Assert.Contains(preview.Warnings, w => w.Contains("ders kodu boş"));
    }

    [Fact]
    public async Task Api_source_list_gives_the_same_preview_as_the_file()
    {
        // Entegrasyon: API'den gelen ders listesi dosyayla aynı karşılaştırmayı ve onay akışını kullanır.
        var fromFile = await PreviewAsync(Service(Sample));
        List<BolognaCourse> api =
        [
            new("BM203", "Ayrık Matematik", 3, 3, 5, [new(1, "Önerme mantığını kavrar."), new(2, "Küme işlemlerini uygular.")]),
            new("BM205", "Veri Yapıları", 3, 3, 5.5m, [new(1, "Bağlı listeleri uygular.")])
        ];
        var fromApi = await Service().PreviewAsync(_org.Cs.Id, _org.TechTerm.Id, api, [], default);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(fromFile), System.Text.Json.JsonSerializer.Serialize(fromApi));
        var applied = await Service().ApplyAsync(_org.Cs.Id, _org.TechTerm.Id, api, [], default);
        Assert.Equal(2, applied.CoursesCreated);
    }
}
