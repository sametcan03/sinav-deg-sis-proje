using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sds.Application.Abstractions;
using Sds.Core.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.DataAccess.Auditing;

/// <summary>Kaydedilmeden önce değişiklikleri tarar, audit_logs satırlarını aynı transaction'a ekler.</summary>
internal sealed class AuditSaveChangesInterceptor(ICurrentUser currentUser) : SaveChangesInterceptor
{
    // Değeri loga yazılmaz, yalnızca "değişti" bilgisi kalır.
    private static readonly HashSet<string> SecretProperties = ["PasswordHash"];

    // Tek başına değiştiğinde log üretmeyen alanlar (giriş sayaçları, zaman damgası).
    private static readonly HashSet<string> NoiseProperties =
        ["UpdatedAt", "FailedLoginCount", "LockedUntil", "LastLoginAt"];

    // Loglanmayan türler: audit_logs'un kendisi, dosya baytları, toplu içe aktarılan satırlar.
    private static readonly HashSet<Type> SkippedTypes =
        [typeof(AuditLog), typeof(ExamFileContent), typeof(OpticalRecord), typeof(ExamAnswer)];

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } db) AddAuditLogs(db);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } db) AddAuditLogs(db);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void AddAuditLogs(DbContext db)
    {
        var now = DateTime.UtcNow;
        var logs = new List<AuditLog>();

        foreach (var entry in db.ChangeTracker.Entries().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            if (SkippedTypes.Contains(entry.Entity.GetType())) continue;

            if (entry is { State: EntityState.Modified, Entity: BaseEntity baseEntity })
                baseEntity.UpdatedAt = now;

            var oldValues = new Dictionary<string, object?>();
            var newValues = new Dictionary<string, object?>();

            foreach (var property in entry.Properties)
            {
                var name = property.Metadata.Name;
                switch (entry.State)
                {
                    case EntityState.Added:
                        newValues[name] = Display(name, property.CurrentValue);
                        break;
                    case EntityState.Deleted:
                        oldValues[name] = Display(name, property.OriginalValue);
                        break;
                    case EntityState.Modified when property.IsModified && !NoiseProperties.Contains(name):
                        if (Equals(property.OriginalValue, property.CurrentValue)) break;
                        oldValues[name] = Display(name, property.OriginalValue);
                        newValues[name] = Display(name, property.CurrentValue);
                        break;
                }
            }

            if (entry.State == EntityState.Modified && newValues.Count == 0) continue;

            var action = entry.State switch
            {
                EntityState.Added => AuditActions.Create,
                EntityState.Deleted => AuditActions.HardDelete,
                _ => IsSoftDelete(entry) ? AuditActions.Delete : ExamStatusAction(entry) ?? AuditActions.Update
            };

            var keyValues = entry.Metadata.FindPrimaryKey()!.Properties
                .Select(k => entry.Property(k.Name).CurrentValue?.ToString());

            logs.Add(new AuditLog
            {
                OccurredAt = now,
                UserId = currentUser.UserId,
                UserEmail = currentUser.Email ?? "system",
                Action = action,
                EntityType = entry.Entity.GetType().Name,
                EntityId = string.Join("/", keyValues),
                OldValues = oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues.Count > 0 ? JsonSerializer.Serialize(newValues) : null,
                IpAddress = currentUser.IpAddress
            });
        }

        if (logs.Count > 0) db.Set<AuditLog>().AddRange(logs);
    }

    private static object? Display(string name, object? value) =>
        SecretProperties.Contains(name) ? "[gizli]" : value is Enum ? value.ToString() : value;

    /// <summary>Sınav durum geçişlerini (kilitleme, kilit açma, arşivleme) ayrı eylem olarak işaretler.</summary>
    private static string? ExamStatusAction(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        if (entry.Entity is not Exam) return null;
        var status = entry.Property(nameof(Exam.Status));
        if (!status.IsModified || Equals(status.OriginalValue, status.CurrentValue)) return null;

        return (status.OriginalValue, status.CurrentValue) switch
        {
            (_, ExamStatus.Locked) => AuditActions.Lock,
            (ExamStatus.Locked, ExamStatus.Completed) => AuditActions.Unlock,
            (_, ExamStatus.Archived) => AuditActions.Archive,
            _ => null
        };
    }

    private static bool IsSoftDelete(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        if (entry.Entity is not ISoftDeletable) return false;
        var flag = entry.Property(nameof(ISoftDeletable.IsDeleted));
        return flag.IsModified && flag.CurrentValue is true && flag.OriginalValue is false;
    }
}
