using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;

namespace Sds.Application.Organization;

public class FacultyService(IAppDbContext db, ICurrentUser currentUser)
{
    public async Task<List<FacultyDto>> ListAsync(CancellationToken ct) =>
        await db.Faculties.AsNoTracking()
            .OrderBy(f => f.Name)
            .Select(f => new FacultyDto(f.Id, f.Name))
            .ToListAsync(ct);

    public async Task<FacultyDto> CreateAsync(FacultyRequest request, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var name = request.Name.Trim();
        if (await db.Faculties.AnyAsync(f => f.Name == name, ct))
            throw new ConflictException("Bu isimde bir fakülte zaten var.");

        var faculty = new Faculty { Name = name };
        db.Faculties.Add(faculty);
        await db.SaveChangesAsync(ct);
        return new FacultyDto(faculty.Id, faculty.Name);
    }

    public async Task<FacultyDto> UpdateAsync(Guid id, FacultyRequest request, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var faculty = await db.Faculties.FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw new NotFoundException("Fakülte bulunamadı.");

        var name = request.Name.Trim();
        if (await db.Faculties.AnyAsync(f => f.Name == name && f.Id != id, ct))
            throw new ConflictException("Bu isimde bir fakülte zaten var.");

        faculty.Name = name;
        await db.SaveChangesAsync(ct);
        return new FacultyDto(faculty.Id, faculty.Name);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        currentUser.EnsureAdmin();

        var faculty = await db.Faculties.FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw new NotFoundException("Fakülte bulunamadı.");

        if (await db.Departments.AnyAsync(d => d.FacultyId == id, ct))
            throw new ConflictException("Fakültenin bölümleri var, önce onlar silinmeli.");

        db.Faculties.Remove(faculty);
        await db.SaveChangesAsync(ct);
    }
}
