using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Users;

public class UserService(IAppDbContext db, IPasswordHasher hasher, ICurrentUser currentUser)
{
    private const UserRoles DepartmentRoles = UserRoles.Instructor | UserRoles.DepartmentHead | UserRoles.Dean;

    public async Task<List<UserDto>> ListAsync(string? search, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(u => u.Email.ToLower().Contains(s) || u.FullName.ToLower().Contains(s));
        }

        var rows = await query.OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id, u.Email, u.FullName, u.StaffNumber, u.Roles, u.IsActive, u.MustChangePassword,
                u.DepartmentId,
                DepartmentName = u.Department != null ? u.Department.Name : null,
                u.LastLoginAt, u.LockedUntil
            })
            .ToListAsync(ct);

        return rows.Select(r => new UserDto(r.Id, r.Email, r.FullName, r.StaffNumber, r.Roles.ToNames(),
            r.IsActive, r.MustChangePassword, r.DepartmentId, r.DepartmentName, r.LastLoginAt, r.LockedUntil)).ToList();
    }

    public async Task<UserDto> GetAsync(Guid id, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var user = await db.Users.AsNoTracking().Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.");
        return Map(user, user.Department?.Name);
    }

    public async Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException("Bu e-posta ile kayıtlı bir kullanıcı var.");

        var roles = RoleParser.Parse(request.Roles);
        var department = await ResolveDepartmentAsync(roles, request.DepartmentId, ct);
        var temporaryPassword = TemporaryPassword.Generate();

        var user = new User
        {
            Email = email,
            FullName = request.FullName.Trim(),
            StaffNumber = request.StaffNumber?.Trim() ?? string.Empty,
            Roles = roles,
            DepartmentId = department?.Id,
            PasswordHash = hasher.Hash(temporaryPassword),
            IsActive = true,
            MustChangePassword = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        return new CreateUserResult(Map(user, department?.Name), temporaryPassword);
    }

    public async Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.");

        var roles = RoleParser.Parse(request.Roles);
        var department = await ResolveDepartmentAsync(roles, request.DepartmentId, ct);

        var losesAdmin = user.Roles.HasFlag(UserRoles.Admin) && (!roles.HasFlag(UserRoles.Admin) || !request.IsActive);
        if (losesAdmin)
        {
            if (user.Id == currentUser.UserId)
                throw new BadRequestException("Kendi Admin yetkinizi kaldıramaz ya da hesabınızı pasife alamazsınız.");

            var otherActiveAdmin = await db.Users.AnyAsync(
                u => u.Id != user.Id && u.IsActive && (u.Roles & UserRoles.Admin) != 0, ct);
            if (!otherActiveAdmin)
                throw new BadRequestException("Sistemde en az bir aktif Admin kalmalı.");
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim().ToLowerInvariant();
            if (email != user.Email && await db.Users.AnyAsync(u => u.Email == email && u.Id != user.Id, ct))
                throw new ConflictException("Bu e-posta ile kayıtlı bir kullanıcı var.");
            user.Email = email;
        }

        user.FullName = request.FullName.Trim();
        user.StaffNumber = request.StaffNumber?.Trim() ?? string.Empty;
        user.Roles = roles;
        user.DepartmentId = department?.Id;
        user.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);

        return Map(user, department?.Name);
    }

    public async Task<ResetPasswordResult> ResetPasswordAsync(Guid id, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.");

        var temporaryPassword = TemporaryPassword.Generate();
        user.PasswordHash = hasher.Hash(temporaryPassword);
        user.MustChangePassword = true;
        user.FailedLoginCount = 0;
        user.LockedUntil = null;

        // Kullanıcının bekleyen şifre sıfırlama talebi varsa bu işlemle karşılanmış olur.
        var pending = await db.PasswordResetRequests
            .Where(r => r.UserId == id && r.Status == ResetRequestStatus.Pending)
            .ToListAsync(ct);
        foreach (var request in pending)
        {
            request.Status = ResetRequestStatus.Approved;
            request.ResolvedByUserId = currentUser.UserId;
            request.ResolvedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);

        return new ResetPasswordResult(temporaryPassword);
    }

    private async Task<Department?> ResolveDepartmentAsync(UserRoles roles, Guid? departmentId, CancellationToken ct)
    {
        if (departmentId is null)
        {
            if ((roles & DepartmentRoles) != 0)
                throw new BadRequestException("Bu rol için bölüm seçilmeli.");
            return null;
        }

        return await db.Departments.FirstOrDefaultAsync(d => d.Id == departmentId, ct)
            ?? throw new BadRequestException("Bölüm bulunamadı.");
    }

    private static UserDto Map(User u, string? departmentName) =>
        new(u.Id, u.Email, u.FullName, u.StaffNumber, u.Roles.ToNames(), u.IsActive,
            u.MustChangePassword, u.DepartmentId, departmentName, u.LastLoginAt, u.LockedUntil);
}
