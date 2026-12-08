using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

/// <summary>
/// Onay talebi: talep eden kullanıcı bir işlemi (ders açma, optik form değişikliği) yetkiliye gönderir.
/// Yetkili onaylarsa işlem talep içeriğiyle (Payload, JSON) uygulanır; reddederse gerekçe yazılır.
/// </summary>
public class ApprovalRequest : BaseEntity
{
    public ApprovalKind Kind { get; set; }
    public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;

    public Guid RequestedByUserId { get; set; }
    public User RequestedByUser { get; set; } = null!;

    /// <summary>Ders talebinde onaylayacak Bölüm Başkanlığının bölümü.</summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>Optik form talebinde onaylayacak Dekanlığın fakültesi.</summary>
    public Guid? FacultyId { get; set; }

    /// <summary>Değiştirilmek istenen kayıt (ör. optik şablon); yeni kayıt talebinde null.</summary>
    public Guid? TargetId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Payload { get; set; } = "{}";
    public string? RequestNote { get; set; }

    public Guid? DecidedByUserId { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }

    /// <summary>Onayla oluşan/değişen kayıt (ör. açılan ders).</summary>
    public Guid? ResultId { get; set; }
}
