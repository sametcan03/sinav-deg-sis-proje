using Sds.Application.Common;
using Sds.Core.Enums;

namespace Sds.Application.Users;

internal static class RoleParser
{
    public static UserRoles Parse(IEnumerable<string> names)
    {
        var roles = UserRoles.None;
        foreach (var name in names)
        {
            if (!Enum.TryParse<UserRoles>(name.Trim(), ignoreCase: true, out var role)
                || role == UserRoles.None
                || !Enum.IsDefined(role))
                throw new BadRequestException($"Geçersiz rol: {name}");
            roles |= role;
        }

        if (roles == UserRoles.None)
            throw new BadRequestException("En az bir rol seçilmeli.");
        return roles;
    }
}
