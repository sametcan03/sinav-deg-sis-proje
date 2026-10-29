using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Mapping;

public record ExamPaperDto(
    Guid FileId, string FileName, string ContentType, long SizeBytes, DateTime UploadedAt,
    int TextLength, string TextPreview, int ParsedQuestionCount = 0);

public class ExamPaperTextRequest
{
    /// <summary>Sınav kağıdının düz metni (sorular).</summary>
    [Required, StringLength(500_000, MinimumLength = 10)]
    public string Text { get; init; } = string.Empty;
}

public record OutcomeLinkDto(
    Guid OutcomeId, int OutcomeNumber, string Code, string Description,
    string Status, string Source, decimal? Confidence, string? Rationale, string? AiModel);

public record QuestionMappingDto(int Number, string? Text, string? Topic, decimal MaxPoints, List<OutcomeLinkDto> Outcomes);

public record ExamMappingDto(
    Guid ExamId, bool HasPaper, string? PaperFileName, bool AiConfigured,
    int SuggestedCount, int ApprovedCount, int UnmappedQuestionCount,
    List<QuestionMappingDto> Questions);

public class SuggestMappingRequest
{
    /// <summary>true: soruların mevcut metin ve konuları da yapay zekanın önerisiyle değiştirilir.</summary>
    public bool OverwriteTopics { get; init; }
}

public class QuestionOutcomesRequest
{
    /// <summary>Sorunun bağlı olduğu kazanımlar (onaylı). Listede olmayan yapay zeka önerileri reddedilir.</summary>
    [Required]
    public List<Guid> OutcomeIds { get; init; } = [];

    /// <summary>Doluysa sorunun konusu güncellenir; "" konuyu siler.</summary>
    [StringLength(200)]
    public string? Topic { get; init; }
}
