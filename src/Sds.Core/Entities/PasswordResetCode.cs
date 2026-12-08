using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>E-postaya gönderilen tek kullanımlık şifre sıfırlama kodu (yalnızca özeti saklanır).</summary>
public class PasswordResetCode : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string CodeHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? UsedAt { get; set; }
}
