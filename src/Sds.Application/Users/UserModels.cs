using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Users;

public record UserDto(
    Guid Id, string Email, string FullName, string? StaffNumber, string[] Roles,
    bool IsActive, bool MustChangePassword, Guid? DepartmentId, string? DepartmentName,
    DateTime? LastLoginAt, DateTime? LockedUntil);

public class CreateUserRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(200)]
    public string FullName { get; init; } = string.Empty;

    [StringLength(50)]
    public string? StaffNumber { get; init; }

    /// <summary>Instructor (Öğretim Elemanı), DepartmentHead (Bölüm Başkanlığı), Dean (Dekanlık Yönetimi)</summary>
    [Required, MinLength(1)]
    public string[] Roles { get; init; } = [];

    public Guid? DepartmentId { get; init; }
}

public class UpdateUserRequest
{
    /// <summary>Boş bırakılırsa e-posta değişmez.</summary>
    [EmailAddress, StringLength(254)]
    public string? Email { get; init; }

    [Required, StringLength(200)]
    public string FullName { get; init; } = string.Empty;

    [StringLength(50)]
    public string? StaffNumber { get; init; }

    [Required, MinLength(1)]
    public string[] Roles { get; init; } = [];

    public Guid? DepartmentId { get; init; }
    public bool IsActive { get; init; } = true;
}

/// <summary>Geçici şifre yalnızca bu yanıtta görünür, bir daha okunamaz.</summary>
public record CreateUserResult(UserDto User, string TemporaryPassword);

public record ResetPasswordResult(string TemporaryPassword);

// ---------- Şifre sıfırlama talepleri ----------

public class PasswordResetSubmitRequest
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; init; } = string.Empty;
}

public record PasswordResetRequestDto(
    Guid Id, Guid UserId, string UserEmail, string UserFullName, string? DepartmentName,
    string Status, DateTime CreatedAt, DateTime? ResolvedAt, string? ResolvedByName);

/// <summary>Onaylanan talep: geçici şifre yalnızca bu yanıtta görünür.</summary>
public record PasswordResetApprovalResult(PasswordResetRequestDto Request, UserDto User, string TemporaryPassword);
