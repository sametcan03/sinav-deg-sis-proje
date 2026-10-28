using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Application.Common;

/// <summary>
/// Servis seviyesinde yetki kontrolü. Controller'daki [Authorize] politikalarına ek olarak
/// iş katmanı da kendini korur; servis başka bir yerden çağrılsa bile kural atlanamaz.
/// </summary>
public static class CurrentUserGuards
{
    public static void EnsureAdmin(this ICurrentUser user) => user.EnsureAnyRole(UserRoles.Admin);

    public static void EnsureAnyRole(this ICurrentUser user, UserRoles allowed)
    {
        if ((user.Roles & allowed) == 0)
            throw new ForbiddenException();
    }
}
