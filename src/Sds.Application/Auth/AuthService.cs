using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Application.Auth;

public class AuthService(
    IUserRepository users,
    IPasswordHasher hasher,
    ITokenService tokens,
    IAuditLogWriter audit)
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    public async Task<LoginOutcome> LoginAsync(LoginRequest request, string? ip, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await users.GetByEmailAsync(email, ct);

        if (user is null)
        {
            hasher.Verify(request.Password, hasher.DummyHash);
            await audit.WriteAsync(new AuditEntry(null, email, AuditActions.LoginFailed, "User", null,
                "Bilinmeyen e-posta", ip), ct);
            return new LoginOutcome(LoginStatus.InvalidCredentials);
        }

        if (user.LockedUntil is { } lockedUntil && lockedUntil > DateTime.UtcNow)
        {
            await audit.WriteAsync(new AuditEntry(user.Id, user.Email, AuditActions.LoginFailed, "User", user.Id,
                "Hesap kilitliyken giriş denendi", ip), ct);
            return new LoginOutcome(LoginStatus.LockedOut);
        }

        if (!hasher.Verify(request.Password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            var summary = $"Hatalı şifre ({user.FailedLoginCount}/{MaxFailedAttempts})";
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockedUntil = DateTime.UtcNow + LockDuration;
                user.FailedLoginCount = 0;
                summary += " - hesap 15 dk kilitlendi";
            }
            await users.SaveChangesAsync(ct);
            await audit.WriteAsync(new AuditEntry(user.Id, user.Email, AuditActions.LoginFailed, "User", user.Id,
                summary, ip), ct);
            return new LoginOutcome(LoginStatus.InvalidCredentials);
        }

        if (!user.IsActive)
        {
            await audit.WriteAsync(new AuditEntry(user.Id, user.Email, AuditActions.LoginFailed, "User", user.Id,
                "Pasif hesap girişi denendi", ip), ct);
            return new LoginOutcome(LoginStatus.InvalidCredentials);
        }

        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        user.LastLoginAt = DateTime.UtcNow;
        await users.SaveChangesAsync(ct);

        var token = tokens.CreateToken(user);
        await audit.WriteAsync(new AuditEntry(user.Id, user.Email, AuditActions.Login, "User", user.Id,
            "Giriş yapıldı", ip), ct);

        var response = new LoginResponse(
            token.AccessToken,
            token.ExpiresAt,
            user.MustChangePassword,
            new UserInfo(user.Id, user.Email, user.FullName, user.Roles.ToNames()));

        return new LoginOutcome(LoginStatus.Success, response);
    }

    public async Task<ChangePasswordOutcome> ChangePasswordAsync(
        Guid userId, ChangePasswordRequest request, string? ip, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return new ChangePasswordOutcome(ChangePasswordStatus.UserNotFound);

        if (!hasher.Verify(request.CurrentPassword, user.PasswordHash))
            return new ChangePasswordOutcome(ChangePasswordStatus.WrongCurrentPassword, "Mevcut şifre hatalı.");

        if (!PasswordPolicy.IsValid(request.NewPassword, out var error))
            return new ChangePasswordOutcome(ChangePasswordStatus.PolicyViolation, error);

        if (request.NewPassword == request.CurrentPassword)
            return new ChangePasswordOutcome(ChangePasswordStatus.PolicyViolation,
                "Yeni şifre mevcut şifreyle aynı olamaz.");

        user.PasswordHash = hasher.Hash(request.NewPassword);
        user.MustChangePassword = false;
        await users.SaveChangesAsync(ct);

        await audit.WriteAsync(new AuditEntry(user.Id, user.Email, AuditActions.Update, "User", user.Id,
            "Şifre değiştirildi", ip), ct);

        return new ChangePasswordOutcome(ChangePasswordStatus.Success);
    }
}
