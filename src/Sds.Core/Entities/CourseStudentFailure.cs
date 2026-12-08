using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>
/// Dersten notundan bağımsız kalma işareti (devamsızlık ya da imza kağıdında eksik). İşaretli öğrencinin dönem harfi
/// en düşük harf olur. Şimdilik elle işaretlenir; devamsızlık sistemi API'den aynı kaydı oluşturabilir (Source).
/// </summary>
public class CourseStudentFailure : BaseEntity
{
    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public Guid StudentId { get; set; }
    public Student Student { get; set; } = null!;

    public CourseFailKind Kind { get; set; }
    public string? Note { get; set; }

    /// <summary>"Elle" ya da dış sistemin adı (ör. "Devamsızlık API").</summary>
    public string Source { get; set; } = "Elle";

    public Guid? MarkedByUserId { get; set; }
}
