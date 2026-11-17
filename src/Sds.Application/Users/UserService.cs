using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.Application.Users;

/// <summary>
/// Kullanıcı hesapları (kurumsal kimlik servisi yokken sistemin kendi arayüzünden; yönerge §2).
/// Dekanlık Yönetimi kendi fakültesindeki hesapları her rolle yönetir ve bölüm başkanı atar.
/// Bölüm Başkanlığı kendi bölümünde yalnızca öğretim elemanı hesaplarını açar, düzenler ve şifrelerini sıfırlar.
/// Her kullanıcı bir bölüme bağlıdır.
/// </summary>
public class UserService(IAppDbContext db, IPasswordHasher hasher, ICurrentUser currentUser, OrgScope org)
{
    /// <summary>Bölüm Başkanlığının verebileceği ve yönetebileceği roller.</summary>
    private const UserRoles HeadGrantable = UserRoles.Instructor;

    public async Task<List<UserDto>> ListAsync(string? search, CancellationToken ct)
    {
        var query = await ManageableUsersAsync(ct);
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
        var query = await ManageableUsersAsync(ct);
        var user = await query.Include(u => u.Department).FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.");
        return Map(user, user.Department?.Name);
    }

    public async Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var roles = RoleParser.Parse(request.Roles);
        var department = await ResolveDepartmentAsync(request.DepartmentId, ct);
        await EnsureCanAssignAsync(department, roles, ct);

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            throw new ConflictException("Bu e-posta ile kayıtlı bir kullanıcı var.");

        var temporaryPassword = TemporaryPassword.Generate();
        var user = new User
        {
            Email = email,
            FullName = request.FullName.Trim(),
            StaffNumber = request.StaffNumber?.Trim() ?? string.Empty,
            Roles = roles,
            DepartmentId = department.Id,
            PasswordHash = hasher.Hash(temporaryPassword),
            IsActive = true,
            MustChangePassword = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        return new CreateUserResult(Map(user, department.Name), temporaryPassword);
    }

    public async Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await LoadManageableAsync(id, ct);

        var roles = RoleParser.Parse(request.Roles);
        var department = await ResolveDepartmentAsync(request.DepartmentId, ct);
        await EnsureCanAssignAsync(department, roles, ct);

        var losesDean = user.Roles.HasFlag(UserRoles.Dean) && (!roles.HasFlag(UserRoles.Dean) || !request.IsActive);
        if (losesDean)
        {
            if (user.Id == currentUser.UserId)
                throw new BadRequestException("Kendi Dekanlık yetkinizi kaldıramaz ya da hesabınızı pasife alamazsınız.");

            var facultyId = await org.FacultyOfDepartmentAsync(user.DepartmentId!.Value, ct);
            var otherDean = await db.Users.AnyAsync(u => u.Id != user.Id && u.IsActive
                && (u.Roles & UserRoles.Dean) != 0 && u.Department!.FacultyId == facultyId, ct);
            if (!otherDean)
                throw new BadRequestException("Fakültede en az bir aktif Dekanlık Yönetimi hesabı kalmalı.");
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
        user.DepartmentId = department.Id;
        user.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);

        return Map(user, department.Name);
    }

    public async Task<ResetPasswordResult> ResetPasswordAsync(Guid id, CancellationToken ct)
    {
        var user = await LoadManageableAsync(id, ct);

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

    /// <summary>Hesap formunda seçilebilecek bölümler: Dekanlık fakültesindekileri, Bölüm Başkanlığı kendi bölümünü.</summary>
    public async Task<List<Organization.DepartmentDto>> AssignableDepartmentsAsync(CancellationToken ct)
    {
        var me = await org.MeAsync(ct);
        var deanFaculty = org.IsDean ? me.FacultyId : null;
        var headDepartment = org.IsDepartmentHead ? me.DepartmentId : null;
        return await db.Departments.AsNoTracking()
            .Where(d => (deanFaculty != null && d.FacultyId == deanFaculty) || (headDepartment != null && d.Id == headDepartment))
            .OrderBy(d => d.Name)
            .Select(d => new Organization.DepartmentDto(d.Id, d.FacultyId, d.Faculty.Name, d.Name))
            .ToListAsync(ct);
    }

    /// <summary>Verilebilecek roller: Dekanlık hepsini, Bölüm Başkanlığı yalnızca öğretim elemanını.</summary>
    public UserRoles[] AssignableRoles() => org.IsDean
        ? [UserRoles.Instructor, UserRoles.DepartmentHead, UserRoles.Dean]
        : org.IsDepartmentHead ? [UserRoles.Instructor] : [];

    /// <summary>
    /// İsteği yapanın yönetebildiği hesaplar: Dekanlık fakültesindeki herkesi, Bölüm Başkanlığı bölümündeki
    /// yalnızca öğretim elemanı hesaplarını (başka yetkisi olmayanları). İkisi birden varsa birleşim.
    /// </summary>
    public async Task<IQueryable<User>> ManageableUsersAsync(CancellationToken ct)
    {
        var me = await org.MeAsync(ct);
        var deanFaculty = org.IsDean ? me.FacultyId : null;
        var headDepartment = org.IsDepartmentHead ? me.DepartmentId : null;
        if (deanFaculty is null && headDepartment is null)
            throw new ForbiddenException("Hesapları Dekanlık Yönetimi ve Bölüm Başkanlığı yönetir.");

        return db.Users.AsNoTracking().Where(u =>
            (deanFaculty != null && u.Department != null && u.Department.FacultyId == deanFaculty)
            || (headDepartment != null && u.DepartmentId == headDepartment && (u.Roles & ~HeadGrantable) == 0));
    }

    /// <summary>Kapsam dışındaki hesap 404 (varlığı sızdırılmaz). Dönen kullanıcı izlenir.</summary>
    private async Task<User> LoadManageableAsync(Guid id, CancellationToken ct)
    {
        var manageable = await ManageableUsersAsync(ct);
        if (!await manageable.AnyAsync(u => u.Id == id, ct))
            throw new NotFoundException("Kullanıcı bulunamadı.");
        return await db.Users.FirstAsync(u => u.Id == id, ct);
    }

    /// <summary>Hesabın bölümü ve rolleri isteği yapanın yetkisinde mi.</summary>
    private async Task EnsureCanAssignAsync(Department department, UserRoles roles, CancellationToken ct)
    {
        if (await org.IsDeanOfAsync(department.FacultyId, ct))
            return;
        if (await org.IsHeadOfAsync(department.Id, ct))
        {
            if ((roles & ~HeadGrantable) != 0)
                throw new ForbiddenException("Bölüm Başkanlığı yalnızca öğretim elemanı hesabı açabilir; bölüm başkanını Dekanlık atar.");
            return;
        }
        throw new ForbiddenException("Bu bölümde hesap yönetme yetkiniz yok.");
    }

    private async Task<Department> ResolveDepartmentAsync(Guid? departmentId, CancellationToken ct)
    {
        if (departmentId is null)
            throw new BadRequestException("Bölüm seçilmeli.", nameof(CreateUserRequest.DepartmentId));
        return await db.Departments.FirstOrDefaultAsync(d => d.Id == departmentId, ct)
            ?? throw new BadRequestException("Bölüm bulunamadı.", nameof(CreateUserRequest.DepartmentId));
    }

    private static UserDto Map(User u, string? departmentName) =>
        new(u.Id, u.Email, u.FullName, u.StaffNumber, u.Roles.ToNames(), u.IsActive,
            u.MustChangePassword, u.DepartmentId, departmentName, u.LastLoginAt, u.LockedUntil);
}
