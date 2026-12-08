using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>
/// Cevap anahtarı ve optik şablonun her kaydı bir sürüm olarak saklanır (içerik jsonb). Eski sürümler değişmez.
/// </summary>
public class VersionSnapshot : BaseEntity
{
    /// <summary>AnswerKey ya da OpticalTemplate.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Cevap anahtarında sınav, optik şablonda şablon kimliği.</summary>
    public Guid OwnerId { get; set; }

    /// <summary>Cevap anahtarında kitapçık (A, B...); şablonda boş.</summary>
    public string Label { get; set; } = string.Empty;

    public int Version { get; set; }
    public string Content { get; set; } = "{}";
    /// <summary>Kaydeden; null: sistem (kurulum ya da geçiş migration'ı).</summary>
    public Guid? CreatedByUserId { get; set; }
}
