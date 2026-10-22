using Sds.Core.Common;

namespace Sds.Core.Entities;

public class Department : BaseEntity
{
    public Guid FacultyId { get; set; }
    public Faculty Faculty { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
}
