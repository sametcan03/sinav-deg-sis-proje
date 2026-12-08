namespace Sds.Application.Reports;

/// <summary>
/// Dönem (ders) değerlendirmesi: vize ve final (girdiyse bütünleme) puanlarından ağırlıklı başarı notu ve harf notu.
/// </summary>
public record TermReportDto(
    TermCourseDto Course,
    List<TermExamDto> Exams,
    TermSummaryDto Summary,
    List<TermStudentDto> Students,
    List<LetterCountDto> LetterDistribution,
    List<HistogramBinDto> WeightedDistribution,
    List<TermOutcomeDto> Outcomes,
    List<string> Warnings,
    int RulesVersion = 0);

public record TermCourseDto(
    Guid Id, string Code, string Name, string AcademicYear, string Term, string DepartmentName, string FacultyName,
    int MidtermWeight, int FinalWeight, List<PlanItemDto>? Plan = null);

/// <summary>Değerlendirme planı bileşeni: tür (Midterm, Final, Project, ...) ve yüzde ağırlık.</summary>
public record PlanItemDto(string Type, int Weight, int Count = 1);

/// <param name="Type">Midterm, Final ya da Makeup.</param>
/// <param name="PassRate">Sınav bazında geçme notunu (100 üzerinden) alanların oranı.</param>
public record TermExamDto(
    Guid Id, string Type, string Name, DateOnly ExamDate, string Format, decimal MaxScore,
    int StudentCount, int AbsentCount, decimal Mean, decimal Min, decimal Max, decimal Median, decimal StdDev, decimal PassRate);

/// <param name="SuccessRate">Dönem sonunda başarılı (geçer harf notu) öğrenci oranı.</param>
public record TermSummaryDto(
    int StudentCount, decimal WeightedMean, decimal WeightedMin, decimal WeightedMax, decimal WeightedMedian,
    decimal WeightedStdDev, int PassedCount, int FailedCount, decimal SuccessRate, decimal MinFinalScore);

/// <param name="Midterm">Vize puanı (100 üzerinden); girmediyse null.</param>
/// <param name="Components">Plandaki öteki bileşenlerin puanı (Project, Homework, ...), 100 üzerinden.</param>
/// <param name="FinalUsed">Ağırlıklı nota katılan sınav: Final, Makeup ya da (ikisine de girmediyse) null.</param>
public record TermStudentDto(
    Guid StudentId, string StudentNo, string FullName,
    decimal? Midterm, string? MidtermLetter, decimal? Final, string? FinalLetter, decimal? Makeup, string? MakeupLetter,
    string? FinalUsed, decimal Weighted, string Letter, bool Passed, string? Note,
    Dictionary<string, decimal?>? Components = null, string? FailKind = null);

public record TermOutcomeDto(string ExamType, string Code, string Description, decimal? SuccessRate, string Level);
