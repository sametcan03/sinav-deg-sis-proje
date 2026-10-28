using System.Security.Claims;
using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Api.Security;

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirst("sub")?.Value, out var id) ? id : null;

    public string? Email => Principal?.FindFirst("email")?.Value;

    public string? FullName => Principal?.FindFirst("name")?.Value;

    public UserRoles Roles =>
        Principal?.FindAll("role").Aggregate(UserRoles.None,
            (acc, claim) => Enum.TryParse<UserRoles>(claim.Value, out var role) ? acc | role : acc)
        ?? UserRoles.None;

    public bool MustChangePassword => Principal?.FindFirst("pwd_change")?.Value == "true";

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
