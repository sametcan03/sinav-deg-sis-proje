using Sds.Application.Organization;
using Sds.Application.Users;
using Sds.Core.Enums;

namespace Sds.Web.Models;

/// <param name="User">Düzenlenen kullanıcı; yeni kullanıcıda null.</param>
/// <param name="Create">Doğrulama hatasında formu yeniden doldurmak için gönderilen değerler.</param>
public record UserFormViewModel(
    UserDto? User, List<DepartmentDto> Departments, CreateUserRequest? Create = null, UpdateUserRequest? Update = null)
{
    public static readonly UserRoles[] AllRoles =
        [UserRoles.Instructor, UserRoles.DepartmentHead, UserRoles.Dean, UserRoles.Rector, UserRoles.Admin];

    public string Email => Update?.Email ?? Create?.Email ?? User?.Email ?? "";
    public string FullName => Update?.FullName ?? Create?.FullName ?? User?.FullName ?? "";
    public string? StaffNumber => Update?.StaffNumber ?? Create?.StaffNumber ?? User?.StaffNumber;
    public string[] Roles => Update?.Roles ?? Create?.Roles ?? User?.Roles ?? [nameof(UserRoles.Instructor)];
    public Guid? DepartmentId => Update?.DepartmentId ?? Create?.DepartmentId ?? User?.DepartmentId;
    public bool IsActive => Update?.IsActive ?? User?.IsActive ?? true;
}

/// <param name="FromRequest">Şifre sıfırlama talebinin onayından gelindiyse true (dönüş bağlantısı taleplere gider).</param>
public record TemporaryPasswordViewModel(UserDto User, string TemporaryPassword, bool IsNew, bool FromRequest = false);
