using System.Text.Json;

namespace Sds.Application.Audit;

public class AuditLogQuery
{
    /// <summary>E-postanın bir kısmı yeterli (büyük/küçük harf fark etmez).</summary>
    public string? UserEmail { get; init; }

    /// <summary>Create, Update, Delete, HardDelete, Login, LoginFailed ...</summary>
    public string? Action { get; init; }

    /// <summary>Faculty, Department, User, Course, CourseInstructor ...</summary>
    public string? EntityType { get; init; }

    public string? EntityId { get; init; }

    /// <summary>UTC. Örn. 2026-10-24T00:00:00Z</summary>
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }

    public int Page { get; init; } = 1;

    /// <summary>En fazla 100.</summary>
    public int PageSize { get; init; } = 50;
}

public record AuditLogDto(
    long Id, DateTime OccurredAt, Guid? UserId, string UserEmail, string Action,
    string EntityType, string? EntityId, string? Summary, string? IpAddress,
    JsonElement? OldValues, JsonElement? NewValues);
