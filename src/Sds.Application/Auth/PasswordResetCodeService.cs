using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Auth;

public enum CodeResetStatus { Success, InvalidCode, PolicyViolation, Mismatch }

public record CodeResetOutcome(CodeResetStatus Status, string? Error = null);

/// <summary>
/// E-postayla şifre sıfırlama: kullanıcı e-postasını girer, kayıtlı ve aktifse 6 haneli tek kullanımlık kod gönderilir
/// (15 dakika geçerli, en fazla 5 deneme; yalnızca özeti saklanır). Kodla yeni şifre belirlenir. Hesabın var olup
/// olmadığı dışarıya belli edilmez. Yöneticiye talep iletme yolu (<see cref="Users.PasswordResetRequestService"/>) da sürer.
/// </summary>
public class PasswordResetCodeService(IAppDbContext db, IPasswordHasher hasher, IEmailSender email, IAuditLogWriter audit, ICurrentUser currentUser)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(60);
    public const int MaxAttempts = 5;

    public async Task SendAsync(string address, CancellationToken ct)
    {
        var normalized = address.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalized && u.IsActive, ct);
        if (user is null)
            return;

        var now = DateTime.UtcNow;
        var active = await db.PasswordResetCodes.Where(c => c.UserId == user.Id && c.UsedAt == null).ToListAsync(ct);
        if (active.Any(c => c.CreatedAt > now - ResendInterval))
            return; // art arda gönderim engellenir
        foreach (var old in active)
            old.UsedAt = now; // önceki kodlar geçersiz

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        db.PasswordResetCodes.Add(new PasswordResetCode { UserId = user.Id, CodeHash = hasher.Hash(code), ExpiresAt = now + Lifetime });
        await db.SaveChangesAsync(ct);

        await email.SendAsync(user.Email, "Şifre sıfırlama kodunuz",
            $"Merhaba {user.FullName},\n\nSınav Değerlendirme Sistemi şifre sıfırlama kodunuz: {code}\n\n" +
            $"Kod {Lifetime.TotalMinutes:0} dakika geçerlidir ve bir kez kullanılabilir. Bu talebi siz yapmadıysanız bu iletiyi " +
            "dikkate almayın; şifreniz değişmez.\n", ct);
        await audit.WriteAsync(new AuditEntry(user.Id, user.Email, AuditActions.Update, "User", user.Id,
            "Şifre sıfırlama kodu e-postaya gönderildi", currentUser.IpAddress), ct);
    }

    public async Task<CodeResetOutcome> ResetAsync(string address, string code, string newPassword, string confirmPassword, CancellationToken ct)
    {
        if (newPassword != confirmPassword)
            return new CodeResetOutcome(CodeResetStatus.Mismatch, "Şifreler eşleşmiyor.");
        if (!PasswordPolicy.IsValid(newPassword, out var policyError))
            return new CodeResetOutcome(CodeResetStatus.PolicyViolation, policyError);

        const string invalid = "Kod geçersiz ya da süresi dolmuş. Yeni kod isteyin.";
        var normalized = address.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalized && u.IsActive, ct);
        var now = DateTime.UtcNow;
        var entry = user is null ? null : await db.PasswordResetCodes
            .Where(c => c.UserId == user.Id && c.UsedAt == null && c.ExpiresAt > now)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (user is null || entry is null)
        {
            hasher.Verify(code, hasher.DummyHash);
            return new CodeResetOutcome(CodeResetStatus.InvalidCode, invalid);
        }

        entry.AttemptCount++;
        var trimmed = code.Trim();
        if (entry.AttemptCount > MaxAttempts || trimmed.Length != 6 || !hasher.Verify(trimmed, entry.CodeHash))
        {
            if (entry.AttemptCount >= MaxAttempts)
                entry.UsedAt = now; // deneme hakkı bitti
            await db.SaveChangesAsync(ct);
            return new CodeResetOutcome(CodeResetStatus.InvalidCode,
                entry.UsedAt is null ? $"Kod hatalı. Kalan deneme: {MaxAttempts - entry.AttemptCount}." : invalid);
        }

        entry.UsedAt = now;
        user.PasswordHash = hasher.Hash(newPassword);
        user.MustChangePassword = false;
        user.FailedLoginCount = 0;
        user.LockedUntil = null;
        // Yöneticiye iletilmiş bekleyen talep varsa kapanır.
        foreach (var request in await db.PasswordResetRequests.Where(r => r.UserId == user.Id && r.Status == ResetRequestStatus.Pending).ToListAsync(ct))
        {
            request.Status = ResetRequestStatus.Approved;
            request.ResolvedAt = now;
        }
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(new AuditEntry(user.Id, user.Email, AuditActions.Update, "User", user.Id,
            "Şifre e-posta koduyla sıfırlandı", currentUser.IpAddress), ct);
        return new CodeResetOutcome(CodeResetStatus.Success);
    }
}
