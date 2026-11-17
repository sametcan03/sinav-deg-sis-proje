namespace Sds.Application.Bologna;

/// <summary>Bologna dosyasından okunan bir ders.</summary>
public record BolognaCourse(string Code, string Name, int? Semester, decimal? Credit, decimal? Ects, List<BolognaOutcome> Outcomes);

public record BolognaOutcome(int Number, string Description);

/// <param name="Kind">Added (yeni), Changed (açıklaması değişti), Removed (Bologna'da yok; silinmez), Kept (soruya bağlı; değiştirilmez).</param>
public record OutcomeChangeDto(int Number, string Kind, string? OldDescription, string? NewDescription, int LinkedQuestionCount);

/// <param name="Status">New (dönemde yok, eklenecek), Changed (bilgisi ya da çıktısı değişti), Same (değişiklik yok).</param>
/// <param name="FieldChanges">"Ad: Eski → Yeni" biçiminde değişen alanlar.</param>
public record CourseChangeDto(
    string Code, string Name, string Status, Guid? CourseId, List<string> FieldChanges, List<OutcomeChangeDto> Outcomes);

/// <summary>Bologna verisi ile dönemdeki derslerin karşılaştırması; onaylanınca uygulanır.</summary>
public record BolognaPreviewDto(
    Guid DepartmentId, Guid AcademicTermId, List<CourseChangeDto> Courses, List<string> Warnings)
{
    public int NewCount => Courses.Count(c => c.Status == "New");
    public int ChangedCount => Courses.Count(c => c.Status == "Changed");
    public bool HasChanges => NewCount + ChangedCount > 0;
}

/// <summary>Uygulama özeti.</summary>
public record BolognaApplyResultDto(int CoursesCreated, int CoursesUpdated, int OutcomesAdded, int OutcomesUpdated,
    int OutcomesKept, List<string> Warnings);
