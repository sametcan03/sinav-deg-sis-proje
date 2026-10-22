namespace Sds.Application.Abstractions;

public record AuditEntry(
    Guid? UserId,
    string UserEmail,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? Summary,
    string? IpAddress);

public interface IAuditLogWriter
{
    Task WriteAsync(AuditEntry entry, CancellationToken ct);
}
