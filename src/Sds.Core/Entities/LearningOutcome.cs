using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class LearningOutcome : BaseEntity
{
    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public int Number { get; set; }
    public string Description { get; set; } = string.Empty;
    public OutcomeSource Source { get; set; } = OutcomeSource.Manual;

    /// <summary>Aynı numaralı çıktının sürümü (1'den başlar). Soruya bağlı çıktının metni değişince yeni sürüm açılır.</summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// Doluysa bu sürümün yerini alan yeni sürüm: eski sınavlar bu kayda bağlı kalır, ders sayfası ve yeni eşleştirmeler
    /// yalnızca güncel sürümü (bu alan boş olanı) kullanır.
    /// </summary>
    public Guid? ReplacedById { get; set; }
    public DateTime? ReplacedAt { get; set; }

    public bool IsCurrent => ReplacedById is null;
}
