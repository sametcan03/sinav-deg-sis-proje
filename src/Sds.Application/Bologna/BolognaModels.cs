namespace Sds.Application.Bologna;

/// <summary>Bologna dosyasından okunan bir ders.</summary>
/// <summary>
/// Bologna'daki bir ders ve öğrenme çıktıları. Dosyadan okunur; üniversitenin Bologna API'si verildiğinde
/// <see cref="IBolognaSource"/> uygulaması aynı kaydı üretir.
/// </summary>
public record BolognaCourse(string Code, string Name, int? Semester, decimal? Credit, decimal? Ects, List<BolognaOutcome> Outcomes);

public record BolognaOutcome(int Number, string Description);

/// <param name="Kind">Added (yeni), Changed (açıklaması değişti), Removed (Bologna'da yok; silinmez), Versioned (soruya bağlı; yeni sürüm açılır, eski sınavlar eskisinde kalır).</param>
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
/// <param name="OutcomesVersioned">Soruya bağlı olduğu için yeni sürümü açılan çıktı sayısı.</param>
public record BolognaApplyResultDto(int CoursesCreated, int CoursesUpdated, int OutcomesAdded, int OutcomesUpdated,
    int OutcomesVersioned, List<string> Warnings);

/// <summary>
/// Bologna veri kaynağı (entegrasyon kararı: üniversite her sistem için ayrı API verecek). API istemcisi bu arayüzü
/// uygular; dönen liste <c>BolognaImportService.PreviewAsync/ApplyAsync</c>'e verilir.
/// </summary>
public interface IBolognaSource
{
    Task<(List<BolognaCourse> Courses, List<string> Warnings)> FetchAsync(string departmentCode, string academicYear, string term,
        CancellationToken ct);
}
