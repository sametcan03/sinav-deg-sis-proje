using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Grading;

/// <param name="Terms">Bu sürüme bağlı dönemler ("2026-2027 Güz (Açık)").</param>
public record GradingRuleSetDto(
    Guid Id, int Version, string Note, DateTime CreatedAt, string? CreatedBy, string? EffectiveFrom,
    List<LetterGradeBand> LetterGrades, string PassingLetter, decimal PassingScore, decimal MinFinalScore,
    int DefaultMidtermWeight, decimal OutcomeWeakThreshold, decimal OutcomeGoodThreshold, List<string> Terms,
    List<Reports.PlanItemDto>? DefaultPlan = null, DateOnly? EffectiveDate = null);

/// <summary>Yeni not kuralları sürümü. Yürürlük dönemi ve sonraki açık dönemlere uygulanır.</summary>
public class GradingRulesRequest
{
    /// <summary>Harf aralıkları; en az birinin alt sınırı 0 olmalı.</summary>
    [Required, MinLength(2)]
    public List<LetterGradeBand> LetterGrades { get; init; } = [];

    [Required, StringLength(4)]
    public string PassingLetter { get; init; } = "DD";

    [Range(0, 100)]
    public decimal PassingScore { get; init; } = 50;

    [Range(0, 100)]
    public decimal MinFinalScore { get; init; } = 50;

    [Range(0, 100)]
    public int DefaultMidtermWeight { get; init; } = 40;

    /// <summary>Yeni derslerin varsayılan değerlendirme planı (bileşen, adet, ağırlık; toplam 100). Verilmezse vize + final.</summary>
    public List<Reports.PlanItemDto>? DefaultPlan { get; init; }

    [Range(0, 100)]
    public decimal OutcomeWeakThreshold { get; init; } = 50;

    [Range(0, 100)]
    public decimal OutcomeGoodThreshold { get; init; } = 70;

    /// <summary>Yürürlük dönemi: fakültenin açık dönemlerinden biri. Bu ve sonraki açık dönemler yeni sürümü kullanır.</summary>
    [Required]
    public Guid ApplyFromTermId { get; init; }

    /// <summary>Yürürlük tarihi; verilmezse yayım günü.</summary>
    public DateOnly? EffectiveDate { get; init; }

    /// <summary>Değişikliğin gerekçesi (denetim için).</summary>
    [Required, StringLength(500, MinimumLength = 3)]
    public string Note { get; init; } = string.Empty;
}
