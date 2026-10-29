using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.OpticalTemplates;
using Sds.Application.Outcomes;
using Sds.Application.Reports;

namespace Sds.Web.Models;

public record WizardStep(int Number, string Title, bool Done);

/// <summary>Sınav sihirbazının bir adımı. Yalnızca o adımın ihtiyaç duyduğu alanlar doludur.</summary>
public class WizardViewModel
{
    public required ExamDto Exam { get; init; }
    public required CourseDto Course { get; init; }
    public required int Step { get; init; }
    public required List<WizardStep> Steps { get; init; }
    public bool IsMultipleChoice => Exam.Format == "MultipleChoice";
    public bool Editable => Exam.CanManage && Exam.Status is "Draft" or "Completed";

    public ClassListDto? ClassList { get; init; }
    public ClassListFileDto? OpticalFile { get; init; }
    public OpticalTemplateDto? Template { get; init; }
    public List<OpticalRecordDto> Records { get; init; } = [];
    public AnswerKeyPageViewModel? Keys { get; init; }
    public List<ExamResultDto> Results { get; init; } = [];
    public ScoreSummaryDto? Summary { get; init; }
    public List<ScoreAdjustmentDto> Adjustments { get; init; } = [];

    /// <summary>Final/bütünlemede öğrencinin dönem harf notu (vize ile ağırlıklı).</summary>
    public Dictionary<Guid, string> TermLetters { get; init; } = [];

    public ExamMappingDto? Mapping { get; init; }
    public List<LearningOutcomeDto> Outcomes { get; init; } = [];
    public ExamPaperDto? Paper { get; init; }

    public string Url(int step) => $"/Wizard/Index/{Exam.Id}?step={step}";
}
