using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sds.Application.Abstractions;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;
using Sds.DataAccess.Seeding;
using Sds.Infrastructure.Auth;

namespace Sds.Application.Tests;

/// <summary>İlk Dekanlık hesabı: kurum verisi dosyası yüklenmiş olsa da açılır, ama yalnız bir kez.</summary>
public class SeedTests
{
    private static ServiceProvider Services()
    {
        var name = Guid.NewGuid().ToString();
        return new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(name))
            .AddSingleton<IPasswordHasher, BcryptPasswordHasher>()
            .BuildServiceProvider();
    }

    [Fact]
    public async Task Admin_is_seeded_even_after_organization_file_and_only_once()
    {
        await using var sp = Services();
        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // Kurum verisi dosyası gibi: "system" adına açılmış öğretim elemanı ve Dekanlık hesapları.
            var faculty = new Faculty { Name = "Teknoloji Fakültesi" };
            var dept = new Department { Name = "Bilgisayar Mühendisliği", Faculty = faculty };
            var dean = new User { Email = "dekan@kurum.edu.tr", FullName = "Kurum Dekanı", Roles = UserRoles.Dean, Department = dept, PasswordHash = "x" };
            db.AddRange(faculty, dept, dean);
            db.AuditLogs.Add(new AuditLog { OccurredAt = DateTime.UtcNow, UserEmail = "system", Action = "Create", EntityType = "User", EntityId = dean.Id.ToString(), Summary = "Kurum verisi" });
            await db.SaveChangesAsync();
        }

        await DbSeeder.SeedAdminAsync(sp, "dekan@sds.local", "GeciciSifre123");
        await DbSeeder.SeedAdminAsync(sp, "ikinci@sds.local", "GeciciSifre123");

        using var check = sp.CreateScope();
        var users = await check.ServiceProvider.GetRequiredService<AppDbContext>().Users.Select(u => u.Email).ToListAsync();
        Assert.Contains("dekan@sds.local", users);
        Assert.DoesNotContain("ikinci@sds.local", users);
    }
}
