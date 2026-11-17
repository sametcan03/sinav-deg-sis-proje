using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Auth;

public class LoginRequest
{
    [Required, StringLength(254)]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(128)]
    public string Password { get; init; } = string.Empty;
}

public class ChangePasswordRequest
{
    [Required, StringLength(128)]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required, StringLength(128)]
    public string NewPassword { get; init; } = string.Empty;
}

public record UserInfo(Guid Id, string Email, string FullName, string[] Roles);

public record LoginResponse(string AccessToken, DateTime ExpiresAt, bool MustChangePassword, UserInfo User);

/// <param name="DepartmentId">Kullanıcının bölümü; Dekanlık ve Bölüm Başkanlığı kapsamı buradan gelir.</param>
public record MeResponse(Guid Id, string? Email, string? Name, string[] Roles, bool MustChangePassword,
    Guid? DepartmentId = null, Guid? FacultyId = null);

public enum LoginStatus { Success, InvalidCredentials, LockedOut }

public record LoginOutcome(LoginStatus Status, LoginResponse? Response = null);

public enum ChangePasswordStatus { Success, WrongCurrentPassword, PolicyViolation, UserNotFound }

public record ChangePasswordOutcome(ChangePasswordStatus Status, string? Message = null);
