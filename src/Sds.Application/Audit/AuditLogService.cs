using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Audit;

/// <summary>Denetim kayıtlarını yalnızca okur. Yazma/değiştirme/silme yolu bilerek yoktur.</summary>
public class AuditLogService(IAppDbContext db, ICurrentUser currentUser)
{
    public async Task<PagedResult<AuditLogDto>> ListAsync(AuditLogQuery filter, CancellationToken ct)
    {
        currentUser.EnsureAnyRole(UserRoles.Admin | UserRoles.Rector | UserRoles.Dean);

        var page = Math.Clamp(filter.Page, 1, 1_000_000);
        var size = Math.Clamp(filter.PageSize, 1, 100);

        var query = db.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.UserEmail))
        {
            var email = filter.UserEmail.Trim().ToLower();
            query = query.Where(a => a.UserEmail.ToLower().Contains(email));
        }
        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            var action = filter.Action.Trim();
            query = query.Where(a => a.Action == action);
        }
        if (!string.IsNullOrWhiteSpace(filter.EntityType))
        {
            var type = filter.EntityType.Trim();
            query = query.Where(a => a.EntityType == type);
        }
        if (!string.IsNullOrWhiteSpace(filter.EntityId))
        {
            var entityId = filter.EntityId.Trim();
            query = query.Where(a => a.EntityId == entityId);
        }
        if (filter.From is { } from)
        {
            var fromUtc = ToUtc(from);
            query = query.Where(a => a.OccurredAt >= fromUtc);
        }
        if (filter.To is { } to)
        {
            var toUtc = ToUtc(to);
            query = query.Where(a => a.OccurredAt <= toUtc);
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id)
            .Skip((page - 1) * size).Take(size)
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>(rows.Select(Map).ToList(), page, size, total);
    }

    public async Task<AuditLogDto> GetAsync(long id, CancellationToken ct)
    {
        currentUser.EnsureAnyRole(UserRoles.Admin | UserRoles.Rector | UserRoles.Dean);

        var row = await db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new NotFoundException("Kayıt bulunamadı.");
        return Map(row);
    }

    // Npgsql, "timestamptz" sütunlarına yalnızca UTC DateTime yazar/karşılaştırır.
    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static AuditLogDto Map(AuditLog a) =>
        new(a.Id, a.OccurredAt, a.UserId, a.UserEmail, a.Action, a.EntityType, a.EntityId,
            a.Summary, a.IpAddress, ParseJson(a.OldValues), ParseJson(a.NewValues));

    private static JsonElement? ParseJson(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<JsonElement>(json);
}
