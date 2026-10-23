using Sds.Core.Enums;

namespace Sds.Application.Abstractions;

/// <summary>İsteği yapan kullanıcı (token'dan okunur). Giriş yapılmamışsa alanlar boştur.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Email { get; }
    UserRoles Roles { get; }
    string? IpAddress { get; }
}
