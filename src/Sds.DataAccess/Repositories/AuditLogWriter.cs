using Sds.Application.Abstractions;
using Sds.Core.Entities;

namespace Sds.DataAccess.Repositories;

internal sealed class AuditLogWriter(AppDbContext db) : IAuditLogWriter
{
    public async Task WriteAsync(AuditEntry e, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.UtcNow,
            UserId = e.UserId,
            UserEmail = e.UserEmail.Length > 200 ? e.UserEmail[..200] : e.UserEmail,
            Action = e.Action,
            EntityType = e.EntityType,
            EntityId = e.EntityId?.ToString(),
            Summary = e.Summary,
            IpAddress = e.IpAddress
        });
        await db.SaveChangesAsync(ct);
    }
}
