using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Core.Enums;

namespace Sds.Application.Common;

/// <summary>
/// Kurum kapsamı: isteği yapanın bölümü ve fakültesi. Yönergedeki rollerin yetki sınırı buradan okunur:
/// Dekanlık Yönetimi kendi fakültesinde, Bölüm Başkanlığı kendi bölümünde yetkilidir. İstek başına bir kez yüklenir.
/// </summary>
public class OrgScope(IAppDbContext db, ICurrentUser currentUser)
{
    public record Me(Guid? DepartmentId, Guid? FacultyId);

    private Me? _me;

    public UserRoles Roles => currentUser.Roles;
    public Guid? UserId => currentUser.UserId;
    public bool IsDean => currentUser.Roles.HasFlag(UserRoles.Dean);
    public bool IsDepartmentHead => currentUser.Roles.HasFlag(UserRoles.DepartmentHead);
    public bool IsInstructor => currentUser.Roles.HasFlag(UserRoles.Instructor);

    public async Task<Me> MeAsync(CancellationToken ct)
    {
        if (_me is not null)
            return _me;
        if (currentUser.UserId is not { } userId)
            return _me = new Me(null, null);

        _me = await db.Users.AsNoTracking()
                  .Where(u => u.Id == userId)
                  .Select(u => new Me(u.DepartmentId, u.Department != null ? u.Department.FacultyId : null))
                  .FirstOrDefaultAsync(ct)
              ?? new Me(null, null);
        return _me;
    }

    /// <summary>Dekanlık Yönetimi kendi fakültesinde.</summary>
    public async Task<bool> IsDeanOfAsync(Guid facultyId, CancellationToken ct) =>
        IsDean && (await MeAsync(ct)).FacultyId == facultyId;

    /// <summary>Bölüm Başkanlığı kendi bölümünde.</summary>
    public async Task<bool> IsHeadOfAsync(Guid departmentId, CancellationToken ct) =>
        IsDepartmentHead && (await MeAsync(ct)).DepartmentId == departmentId;

    /// <summary>Dekanlık rolü yoksa ya da fakülte başkasınınsa 403.</summary>
    public async Task EnsureDeanOfAsync(Guid facultyId, CancellationToken ct, string? message = null)
    {
        if (!await IsDeanOfAsync(facultyId, ct))
            throw new ForbiddenException(message ?? "Bu işlem yalnızca fakültenin Dekanlık Yönetimine açıktır.");
    }

    /// <summary>Bölüm Başkanlığı rolü yoksa ya da bölüm başkasınınsa 403.</summary>
    public async Task EnsureHeadOfAsync(Guid departmentId, CancellationToken ct, string? message = null)
    {
        if (!await IsHeadOfAsync(departmentId, ct))
            throw new ForbiddenException(message ?? "Bu işlem yalnızca bölümün Bölüm Başkanlığına açıktır.");
    }

    /// <summary>Dekanlık rolü varsa fakültesini döner, yoksa 403. Fakültesiz Dekanlık hesabı da 403 alır.</summary>
    public async Task<Guid> RequireDeanFacultyAsync(CancellationToken ct)
    {
        if (!IsDean || (await MeAsync(ct)).FacultyId is not { } facultyId)
            throw new ForbiddenException("Bu işlem yalnızca Dekanlık Yönetimine açıktır.");
        return facultyId;
    }

    public async Task<Guid> FacultyOfDepartmentAsync(Guid departmentId, CancellationToken ct) =>
        await db.Departments.Where(d => d.Id == departmentId).Select(d => (Guid?)d.FacultyId).FirstOrDefaultAsync(ct)
        ?? throw new BadRequestException("Bölüm bulunamadı.", "DepartmentId");
}
