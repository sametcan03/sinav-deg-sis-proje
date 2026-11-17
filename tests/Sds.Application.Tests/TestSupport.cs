using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Core.Enums;
using Sds.DataAccess;

namespace Sds.Application.Tests;

public class FakeCurrentUser : ICurrentUser
{
    public Guid? UserId { get; set; } = Guid.NewGuid();
    public string? Email => "test@test.local";
    public string? FullName => "Test";
    public UserRoles Roles { get; set; } = UserRoles.Admin;
    public bool MustChangePassword => false;
    public string? IpAddress => null;
}

public static class TestDb
{
    /// <summary>Her çağrıda boş, bellek içi bir veritabanı.</summary>
    public static AppDbContext Create() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);
}
