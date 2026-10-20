using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class PasswordResetRequest : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public ResetRequestStatus Status { get; set; } = ResetRequestStatus.Pending;

    public Guid? ResolvedByUserId { get; set; }
    public User? ResolvedByUser { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
