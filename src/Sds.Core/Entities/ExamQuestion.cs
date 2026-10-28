using Sds.Core.Common;

namespace Sds.Core.Entities;

public class ExamQuestion : BaseEntity
{
    public Guid ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public int Number { get; set; }
    public decimal MaxPoints { get; set; }
    public string? Text { get; set; }

    /// <summary>Sorunun konusu (ör. "Koşullu olasılık"). Yapay zeka önerir, öğretim üyesi düzeltebilir.</summary>
    public string? Topic { get; set; }
}
