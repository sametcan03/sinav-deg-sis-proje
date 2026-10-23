using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Organization;

public record FacultyDto(Guid Id, string Name);

public class FacultyRequest
{
    [Required, StringLength(200)]
    public string Name { get; init; } = string.Empty;
}

public record DepartmentDto(Guid Id, Guid FacultyId, string FacultyName, string Name);

public class DepartmentRequest
{
    [Required]
    public Guid FacultyId { get; init; }

    [Required, StringLength(200)]
    public string Name { get; init; } = string.Empty;
}
