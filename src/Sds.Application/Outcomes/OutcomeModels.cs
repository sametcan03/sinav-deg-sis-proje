using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Outcomes;

public record LearningOutcomeDto(Guid Id, int Number, string Code, string Description, string Source, int LinkedQuestionCount);

public class LearningOutcomeRequest
{
    /// <summary>Boş bırakılırsa sıradaki numara verilir.</summary>
    [Range(1, 999)]
    public int? Number { get; init; }

    [Required, StringLength(1000, MinimumLength = 3)]
    public string Description { get; init; } = string.Empty;

    /// <summary>Manual ya da Bologna.</summary>
    public OutcomeSource Source { get; init; } = OutcomeSource.Manual;
}

public class OutcomeImportRequest
{
    /// <summary>
    /// Her satıra bir kazanım. "1. ...", "ÖÇ1: ...", "K2) ..." gibi numaralı satırlar tanınır;
    /// numaralı listede numarasız satırlar önceki kazanımın devamı sayılır.
    /// </summary>
    [Required, StringLength(100_000, MinimumLength = 3)]
    public string Text { get; init; } = string.Empty;

    /// <summary>true: dersin mevcut kazanımları silinip yerine konur. false: aynı numaralı olanlar güncellenir, diğerleri eklenir.</summary>
    public bool Replace { get; init; }

    public OutcomeSource Source { get; init; } = OutcomeSource.Manual;
}

public record OutcomeImportResultDto(int Created, int Updated, int Deleted, List<LearningOutcomeDto> Outcomes);
