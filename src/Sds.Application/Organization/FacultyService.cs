using Microsoft.EntityFrameworkCore;
using Sds.Application.Common;
using Sds.Application.Abstractions;

namespace Sds.Application.Organization;

/// <summary>
/// Fakülteler. Yönergede fakülte tanımlayan bir rol yoktur: fakülteler kurulumda (kurum verisi dosyası ya da ilk
/// Dekanlık hesabı ayarı) oluşur. Dekanlık Yönetimi kendi fakültesinin adını düzenleyebilir.
/// </summary>
public class FacultyService(IAppDbContext db, OrgScope org)
{
    public async Task<List<FacultyDto>> ListAsync(CancellationToken ct)
    {
        var mine = org.IsDean ? (await org.MeAsync(ct)).FacultyId : null;
        return await db.Faculties.AsNoTracking()
            .OrderBy(f => f.Name)
            .Select(f => new FacultyDto(f.Id, f.Name, f.Id == mine))
            .ToListAsync(ct);
    }

    public async Task<FacultyDto> UpdateAsync(Guid id, FacultyRequest request, CancellationToken ct)
    {
        var faculty = await db.Faculties.FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw new NotFoundException("Fakülte bulunamadı.");
        await org.EnsureDeanOfAsync(faculty.Id, ct, "Fakülte adını yalnızca fakültenin Dekanlık Yönetimi değiştirir.");

        var name = request.Name.Trim();
        if (await db.Faculties.AnyAsync(f => f.Name == name && f.Id != id, ct))
            throw new ConflictException("Bu isimde bir fakülte zaten var.");

        faculty.Name = name;
        await db.SaveChangesAsync(ct);
        return new FacultyDto(faculty.Id, faculty.Name, true);
    }
}
