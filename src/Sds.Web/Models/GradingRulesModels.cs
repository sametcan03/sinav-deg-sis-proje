using Sds.Application.Grading;
using Sds.Application.Terms;

namespace Sds.Web.Models;

/// <param name="Versions">Yeniden eskiye sürümler; ilki en son yayımlanan.</param>
/// <param name="OpenTerms">Yürürlük dönemi olarak seçilebilecek açık dönemler.</param>
public record GradingRulesViewModel(List<GradingRuleSetDto> Versions, List<AcademicTermDto> OpenTerms, GradingRulesRequest? Posted)
{
    public GradingRuleSetDto? Latest => Versions.FirstOrDefault();

    /// <summary>Formdaki harf satırları: gönderilen ya da son sürümünkiler, düzenleme için iki boş satırla.</summary>
    public List<LetterGradeBand> FormBands =>
        [.. Posted?.LetterGrades ?? Latest?.LetterGrades ?? GradingPolicy.DefaultLetterGrades.ToList(), new(), new()];

    public string PassingLetter => Posted?.PassingLetter ?? Latest?.PassingLetter ?? "DD";
    public decimal PassingScore => Posted?.PassingScore ?? Latest?.PassingScore ?? 50;
    public decimal MinFinalScore => Posted?.MinFinalScore ?? Latest?.MinFinalScore ?? 50;
    public int DefaultMidtermWeight => Posted?.DefaultMidtermWeight ?? Latest?.DefaultMidtermWeight ?? 40;

    /// <summary>Varsayılan değerlendirme planı (tür → adet, ağırlık); formda her bileşenin satırı.</summary>
    public Dictionary<string, Sds.Application.Reports.PlanItemDto> DefaultPlan =>
        (Posted?.DefaultPlan ?? Latest?.DefaultPlan
         ?? AssessmentPlan.Legacy(DefaultMidtermWeight).Select(p => new Sds.Application.Reports.PlanItemDto(p.Type.ToString(), p.Weight, p.Count)).ToList())
        .ToDictionary(p => p.Type);
    public decimal OutcomeWeakThreshold => Posted?.OutcomeWeakThreshold ?? Latest?.OutcomeWeakThreshold ?? 50;
    public decimal OutcomeGoodThreshold => Posted?.OutcomeGoodThreshold ?? Latest?.OutcomeGoodThreshold ?? 70;
}
