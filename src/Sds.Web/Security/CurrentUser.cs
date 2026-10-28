using System.Security.Claims;
using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Web.Security;

/// <summary>Oturum çerezindeki kullanıcı. Claim adları API'deki JWT ile aynıdır.</summary>
internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirst(Claims.Subject)?.Value, out var id) ? id : null;

    public string? Email => Principal?.FindFirst(Claims.Email)?.Value;

    public string? FullName => Principal?.FindFirst(Claims.Name)?.Value;

    public UserRoles Roles =>
        Principal?.FindAll(Claims.Role).Aggregate(UserRoles.None,
            (acc, claim) => Enum.TryParse<UserRoles>(claim.Value, out var role) ? acc | role : acc)
        ?? UserRoles.None;

    public bool MustChangePassword => Principal?.FindFirst(Claims.PasswordChange)?.Value == "true";

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}

public static class Claims
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";
    public const string PasswordChange = "pwd_change";
}
