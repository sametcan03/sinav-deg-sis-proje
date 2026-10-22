namespace Sds.Core.Enums;

public static class UserRolesExtensions
{
    public static string[] ToNames(this UserRoles roles) =>
        Enum.GetValues<UserRoles>()
            .Where(r => r != UserRoles.None && roles.HasFlag(r))
            .Select(r => r.ToString())
            .ToArray();
}
