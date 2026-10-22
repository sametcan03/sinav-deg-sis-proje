namespace Sds.Core.Enums;

[Flags]
public enum UserRoles
{
    None = 0,
    Instructor = 1,
    Admin = 2,
    DepartmentHead = 4,
    Dean = 8,
    Rector = 16
}
