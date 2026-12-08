using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class Exam : BaseEntity, ISoftDeletable
{
    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public DateOnly ExamDate { get; set; }

    public ExamType Type { get; set; }
    public ExamFormat Format { get; set; }
    public ExamStatus Status { get; set; } = ExamStatus.Draft;

    public int QuestionCount { get; set; }

    /// <summary>Karma sınavda çoktan seçmeli soru sayısı (1..QuestionCount-1); 1..k çoktan seçmeli, k+1..n açık uçlu.</summary>
    public int? MultipleChoiceCount { get; set; }
    public decimal MaxScore { get; set; } = 100;
    public int BookletCount { get; set; } = 1;
    public bool DistributePointsDynamically { get; set; } = true;
    public bool AllowMultipleCorrectOptions { get; set; }

    public Guid? OpticalTemplateId { get; set; }

    /// <summary>3.5 Son puanlamada kullanılan cevap anahtarı sürümleri (jsonb): {"A":2,"B":1}.</summary>
    public string? AnswerKeyVersions { get; set; }

    /// <summary>3.5 Optik verinin okunduğu şablon sürümü.</summary>
    public int? OpticalTemplateVersion { get; set; }
    public OpticalTemplate? OpticalTemplate { get; set; }

    public Guid CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;

    public DateTime? LockedAt { get; set; }
    public Guid? LockedByUserId { get; set; }

    public DateTime? ArchivedAt { get; set; }
    public string? ArchiveReference { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedByUserId { get; set; }

    public ICollection<ExamFile> Files { get; set; } = new List<ExamFile>();
    public ICollection<ExamQuestion> Questions { get; set; } = new List<ExamQuestion>();
    public ICollection<AnswerKey> AnswerKeys { get; set; } = new List<AnswerKey>();
    public ICollection<ExamResult> Results { get; set; } = new List<ExamResult>();
    public ICollection<ExamStudent> Students { get; set; } = new List<ExamStudent>();
}
