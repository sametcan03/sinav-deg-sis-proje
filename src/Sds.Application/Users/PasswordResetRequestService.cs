using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Users;

/// <summary>
/// "Şifremi unuttum" talepleri: kullanıcı (giriş yapmadan) talep eder; hesabı yönetebilen Dekanlık Yönetimi ya da
/// Bölüm Başkanlığı (bkz. <see cref="UserService.ManageableUsersAsync"/>) onaylar ya da reddeder.
/// Onayda yeni geçici şifre üretilir; kullanıcı ilk girişte değiştirmek zorundadır.
/// Hesabın varlığı dışarıya sızdırılmaz: talep gönderimi her durumda aynı şekilde sonuçlanır.
/// </summary>
public class PasswordResetRequestService(IAppDbContext db, ICurrentUser currentUser, UserService users)
{
    /// <summary>Giriş yapmadan çağrılır. Kayıtlı ve aktif kullanıcı için, bekleyen talebi yoksa yeni talep açar.</summary>
    public async Task SubmitAsync(PasswordResetSubmitRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Email == email && u.IsActive)
            .Select(u => new { u.Id })
            .FirstOrDefaultAsync(ct);
        if (user is null)
            return;

        var hasPending = await db.PasswordResetRequests
            .AnyAsync(r => r.UserId == user.Id && r.Status == ResetRequestStatus.Pending, ct);
        if (hasPending)
            return;

        db.PasswordResetRequests.Add(new PasswordResetRequest { UserId = user.Id });
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<PasswordResetRequestDto>> ListAsync(ResetRequestStatus? status, CancellationToken ct)
    {
        var manageable = await users.ManageableUsersAsync(ct);
        var query = db.PasswordResetRequests.AsNoTracking().Where(r => manageable.Any(u => u.Id == r.UserId));
        if (status is { } s)
            query = query.Where(r => r.Status == s);

        return await query
            .OrderBy(r => r.Status == ResetRequestStatus.Pending ? 0 : 1)
            .ThenByDescending(r => r.CreatedAt)
            .Take(200)
            .Select(r => new PasswordResetRequestDto(
                r.Id, r.UserId, r.User.Email, r.User.FullName,
                r.User.Department != null ? r.User.Department.Name : null,
                r.Status.ToString(), r.CreatedAt, r.ResolvedAt,
                r.ResolvedByUser != null ? r.ResolvedByUser.FullName : null))
            .ToListAsync(ct);
    }

    public async Task<int> PendingCountAsync(CancellationToken ct)
    {
        var manageable = await users.ManageableUsersAsync(ct);
        return await db.PasswordResetRequests.CountAsync(
            r => r.Status == ResetRequestStatus.Pending && manageable.Any(u => u.Id == r.UserId), ct);
    }

    /// <summary>Talebi onaylar: kullanıcıya yeni geçici şifre üretir (talep de kapanır).</summary>
    public async Task<PasswordResetApprovalResult> ApproveAsync(Guid id, CancellationToken ct)
    {
        var request = await PendingAsync(id, ct);
        var result = await users.ResetPasswordAsync(request.UserId, ct); // bekleyen talepleri de onaylı yapar
        var dto = (await ListAsync(null, ct)).First(r => r.Id == id);
        return new PasswordResetApprovalResult(dto, await users.GetAsync(request.UserId, ct), result.TemporaryPassword);
    }

    public async Task<PasswordResetRequestDto> RejectAsync(Guid id, CancellationToken ct)
    {
        var request = await PendingAsync(id, ct);
        request.Status = ResetRequestStatus.Rejected;
        request.ResolvedByUserId = currentUser.UserId;
        request.ResolvedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await ListAsync(null, ct)).First(r => r.Id == id);
    }

    private async Task<PasswordResetRequest> PendingAsync(Guid id, CancellationToken ct)
    {
        // Kapsam ayrı sorguyla kontrol edilir: kapsam sorgusu AsNoTracking; aynı sorguya katılırsa talep izlenmez
        // ve yapılan değişiklik kaydedilmez.
        var manageable = await users.ManageableUsersAsync(ct);
        var request = await db.PasswordResetRequests.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (request is null || !await manageable.AnyAsync(u => u.Id == request.UserId, ct))
            throw new NotFoundException("Talep bulunamadı.");
        if (request.Status != ResetRequestStatus.Pending)
            throw new ConflictException("Bu talep zaten sonuçlandırılmış.");
        return request;
    }
}
