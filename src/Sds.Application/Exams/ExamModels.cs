using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Exams;

public record ExamQuestionDto(Guid Id, int Number, decimal MaxPoints, string? Text, string? Topic);

/// <summary>Listede <see cref="Questions"/> boş (null) gelir; detayda doludur.</summary>
public record ExamDto(
    Guid Id, Guid CourseId, string CourseCode, string CourseName,
    string Name, DateOnly ExamDate, string Type, string Format, string Status,
    int QuestionCount, decimal MaxScore, int BookletCount,
    bool DistributePointsDynamically, bool AllowMultipleCorrectOptions,
    Guid? OpticalTemplateId, string? OpticalTemplateName,
    string CreatedByName, DateTime CreatedAt, DateTime? LockedAt,
    DateTime? ArchivedAt, string? ArchiveReference,
    bool QuestionsReady, bool CanManage,
    List<ExamQuestionDto>? Questions, int? MultipleChoiceCount = null,
    Dictionary<string, int>? AnswerKeyVersions = null, int? OpticalTemplateVersion = null);

public class ExamRequest
{
    [Required, StringLength(200)]
    public string Name { get; init; } = string.Empty;

    [Required]
    public DateOnly ExamDate { get; init; }

    /// <summary>Midterm, Final, Makeup</summary>
    public ExamType Type { get; init; }

    /// <summary>MultipleChoice, OpenEnded, Mixed</summary>
    public ExamFormat Format { get; init; }

    /// <summary>Karma sınavda çoktan seçmeli soru sayısı: 1..k optik, k+1..n açık uçlu.</summary>
    [Range(1, 199)]
    public int? MultipleChoiceCount { get; init; }

    [Range(1, 200)]
    public int QuestionCount { get; init; }

    [Range(typeof(decimal), "0.01", "1000")]
    public decimal MaxScore { get; init; } = 100;

    /// <summary>Kitapçık sayısı (A, B, C...). Klasik sınavda 1 olmalı.</summary>
    [Range(1, 10)]
    public int BookletCount { get; init; } = 1;

    /// <summary>true: soru puanlarını sistem eşit dağıtır. false: puanlar soru bazında girilir.</summary>
    public bool DistributePointsDynamically { get; init; } = true;

    public bool AllowMultipleCorrectOptions { get; init; }

    public Guid? OpticalTemplateId { get; init; }
}

public class CreateExamRequest : ExamRequest
{
    [Required]
    public Guid CourseId { get; init; }
}

public class ExamQuestionItem
{
    [Range(1, 200)]
    public int Number { get; init; }

    /// <summary>Puanlar dinamik dağıtılıyorsa dikkate alınmaz.</summary>
    public decimal? MaxPoints { get; init; }

    [StringLength(4000)]
    public string? Text { get; init; }
}

public class ExamQuestionsRequest
{
    [Required]
    public List<ExamQuestionItem> Questions { get; init; } = [];
}

public class ArchiveExamRequest
{
    /// <summary>Fiziksel/elektronik arşiv referansı (klasör no, belge no vb.).</summary>
    [Required, StringLength(500)]
    public string Reference { get; init; } = string.Empty;
}
