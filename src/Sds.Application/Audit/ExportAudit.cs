using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Application.Audit;

/// <summary>
/// 5.3 Toplu raporlar öğrenci kimliği gizli iner; kimlikli liste açıkça istenir ve bu indirme denetim kaydına yazılır.
/// </summary>
public class ExportAudit(IAuditLogWriter writer, ICurrentUser user)
{
    public Task IdentifiedAsync(string entityType, Guid entityId, string what, CancellationToken ct) =>
        writer.WriteAsync(new AuditEntry(user.UserId, user.Email ?? "system", AuditActions.Export, entityType, entityId,
            $"Kimlikli {what} indirildi", user.IpAddress), ct);
}
