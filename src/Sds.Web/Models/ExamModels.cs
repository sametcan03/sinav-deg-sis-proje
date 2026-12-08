using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.OpticalTemplates;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Core.Enums;

namespace Sds.Web.Models;

/// <summary>Sınav sayfalarının üst kısmı (başlık, durum, işlemler, sekmeler).</summary>
public record ExamHeaderViewModel(ExamDto Exam, string ActiveTab);

public record ExamFormViewModel(
    ExamDto? Exam, List<OpticalTemplateDto> Templates, List<CourseDto> Courses, ExamRequest? Posted = null, Guid? CourseId = null)
{
    public string Name => Posted?.Name ?? Exam?.Name ?? "";
    public DateOnly ExamDate => Posted?.ExamDate ?? Exam?.ExamDate ?? DateOnly.FromDateTime(DateTime.Today);
    public string Type => Posted?.Type.ToString() ?? Exam?.Type ?? nameof(ExamType.Midterm);
    public string Format => Posted?.Format.ToString() ?? Exam?.Format ?? nameof(ExamFormat.MultipleChoice);
    public int QuestionCount => Posted?.QuestionCount ?? Exam?.QuestionCount ?? 20;
    public int? MultipleChoiceCount => Posted?.MultipleChoiceCount ?? Exam?.MultipleChoiceCount;
    public decimal MaxScore => Posted?.MaxScore ?? Exam?.MaxScore ?? 100;
    public int BookletCount => Posted?.BookletCount ?? Exam?.BookletCount ?? 1;
    public bool Dynamic => Posted?.DistributePointsDynamically ?? Exam?.DistributePointsDynamically ?? true;
    public bool MultipleCorrect => Posted?.AllowMultipleCorrectOptions ?? Exam?.AllowMultipleCorrectOptions ?? false;
    public Guid? TemplateId => Posted is not null ? Posted.OpticalTemplateId : Exam?.OpticalTemplateId;
    public Guid? SelectedCourseId => (Posted as CreateExamRequest)?.CourseId ?? CourseId;
}

public record StudentAnalysisPageViewModel(ExamDto Exam, StudentAnalysisDto Analysis);

public record ScoreGridPageViewModel(ExamDto Exam, ScoreGridDto Grid);

public record ExamHistoryViewModel(ExamDto Exam, List<Sds.Application.Common.VersionDto> KeyVersions, List<ScoreChangeDto> Changes);

public record ExamDetailsViewModel(ExamDto Exam, ExamFormViewModel Form);

public class AnswerKeyForm
{
    public List<string?> Answers { get; set; } = [];

    /// <summary>Virgülle ayrılmış asıl soru numaraları (ör. "5,4,3,2,1").</summary>
    public string? QuestionOrder { get; set; }
}

/// <param name="Records">Optik dosyanın satırları: cevap anahtarı bunlardan birinden seçilebilir.</param>
public record AnswerKeyPageViewModel(
    ExamDto Exam, List<string> Booklets, Dictionary<string, AnswerKeyDto> Keys, int OptionCount, List<OpticalRecordDto> Records,
    AnswerKeyDraftDto? Draft = null, bool AiConfigured = false);

public record OpticalPageViewModel(
    ExamDto Exam, List<OpticalRecordDto> Records, MatchStatus? Filter, OpticalImportResultDto? LastImport);

public record ResultsPageViewModel(ExamDto Exam, List<ExamResultDto> Results, ScoreSummaryDto Summary);

public record ResultDetailViewModel(ExamDto Exam, ExamResultDetailDto Detail, List<Sds.Application.Reports.StudentOutcomeDto>? Outcomes = null);

public record MappingPageViewModel(ExamDto Exam, ExamMappingDto Mapping, ExamPaperDto? Paper, List<LearningOutcomeDto> Outcomes);

public record ReportPageViewModel(ExamDto Exam, ExamReportDto Report, bool AiConfigured,
    List<Sds.Application.Improvements.ImprovementDto>? Improvements = null,
    Dictionary<int, List<QuestionUsageDto>>? History = null);

/// <summary>Optikte okunmayan öğrenci için cevap girişi kutusu (sihirbaz 3. adım ve Optik sayfası).</summary>
/// <param name="Controller">Formun gönderileceği denetleyici ("Wizard" ya da "Exams").</param>
/// <param name="Students">Seçilebilecek öğrenciler (sınıf listesinde optik kaydı olmayanlar); boşsa numara yazılır.</param>
public record ManualAnswersViewModel(ExamDto Exam, string Controller, List<(string No, string Name)> Students, int OptionCount,
    List<OpticalRecordDto> Entered);
