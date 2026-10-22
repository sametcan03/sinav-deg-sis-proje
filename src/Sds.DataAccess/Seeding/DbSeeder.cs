using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.DataAccess.Seeding;

public static class DbSeeder
{
    /// <summary>Hiç kullanıcı yoksa, verilen bilgilerle ilk Admin'i oluşturur (geçici şifre, ilk girişte değişmek zorunda).</summary>
    public static async Task SeedAdminAsync(IServiceProvider services, string? email, string? password,
        CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        if (await db.Users.AnyAsync(ct)) return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var admin = new User
        {
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = hasher.Hash(password),
            FullName = "Sistem Yöneticisi",
            Roles = UserRoles.Admin,
            IsActive = true,
            MustChangePassword = true
        };
        db.Users.Add(admin);
        db.AuditLogs.Add(new AuditLog
        {
            OccurredAt = DateTime.UtcNow,
            UserEmail = "system",
            Action = AuditActions.Create,
            EntityType = "User",
            EntityId = admin.Id.ToString(),
            Summary = "İlk Admin hesabı oluşturuldu (seed)"
        });
        await db.SaveChangesAsync(ct);
    }
}
