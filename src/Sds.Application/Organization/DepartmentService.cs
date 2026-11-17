using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;

namespace Sds.Application.Organization;

/// <summary>Bölümler. Listeyi herkes görür; tanımlama, düzenleme ve silme fakültenin Dekanlık Yönetimindedir.</summary>
public class DepartmentService(IAppDbContext db, OrgScope org)
{
    public async Task<List<DepartmentDto>> ListAsync(Guid? facultyId, CancellationToken ct) =>
        await db.Departments.AsNoTracking()
            .Where(d => facultyId == null || d.FacultyId == facultyId)
            .OrderBy(d => d.Faculty.Name).ThenBy(d => d.Name)
            .Select(d => new DepartmentDto(d.Id, d.FacultyId, d.Faculty.Name, d.Name))
            .ToListAsync(ct);

    public async Task<DepartmentDto> CreateAsync(DepartmentRequest request, CancellationToken ct)
    {
        var faculty = await db.Faculties.FirstOrDefaultAsync(f => f.Id == request.FacultyId, ct)
            ?? throw new BadRequestException("Fakülte bulunamadı.");
        await org.EnsureDeanOfAsync(faculty.Id, ct, "Bölümü yalnızca fakültenin Dekanlık Yönetimi tanımlar.");

        var name = request.Name.Trim();
        if (await db.Departments.AnyAsync(d => d.FacultyId == faculty.Id && d.Name == name, ct))
            throw new ConflictException("Bu fakültede aynı isimde bir bölüm zaten var.");

        var department = new Department { FacultyId = faculty.Id, Name = name };
        db.Departments.Add(department);
        await db.SaveChangesAsync(ct);
        return new DepartmentDto(department.Id, faculty.Id, faculty.Name, department.Name);
    }

    public async Task<DepartmentDto> UpdateAsync(Guid id, DepartmentRequest request, CancellationToken ct)
    {
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException("Bölüm bulunamadı.");
        await org.EnsureDeanOfAsync(department.FacultyId, ct, "Bölümü yalnızca fakültenin Dekanlık Yönetimi düzenler.");
        if (request.FacultyId != department.FacultyId)
            throw new BadRequestException("Bölüm başka fakülteye taşınamaz.", nameof(DepartmentRequest.FacultyId));
        var faculty = await db.Faculties.FirstAsync(f => f.Id == department.FacultyId, ct);

        var name = request.Name.Trim();
        if (await db.Departments.AnyAsync(d => d.FacultyId == faculty.Id && d.Name == name && d.Id != id, ct))
            throw new ConflictException("Bu fakültede aynı isimde bir bölüm zaten var.");

        department.FacultyId = faculty.Id;
        department.Name = name;
        await db.SaveChangesAsync(ct);
        return new DepartmentDto(department.Id, faculty.Id, faculty.Name, department.Name);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var department = await db.Departments.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException("Bölüm bulunamadı.");
        await org.EnsureDeanOfAsync(department.FacultyId, ct, "Bölümü yalnızca fakültenin Dekanlık Yönetimi siler.");

        var inUse = await db.Users.AnyAsync(u => u.DepartmentId == id, ct)
            || await db.Courses.IgnoreQueryFilters().AnyAsync(c => c.DepartmentId == id, ct);
        if (inUse)
            throw new ConflictException("Bölümde kullanıcı ya da ders var, silinemez.");

        db.Departments.Remove(department);
        await db.SaveChangesAsync(ct);
    }
}
