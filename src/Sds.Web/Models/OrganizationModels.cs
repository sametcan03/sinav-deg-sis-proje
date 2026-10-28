using Sds.Application.Organization;

namespace Sds.Web.Models;

public record DepartmentsViewModel(List<DepartmentDto> Departments, List<FacultyDto> Faculties, Guid? FacultyId);

public record DepartmentEditViewModel(DepartmentDto Department, List<FacultyDto> Faculties);
