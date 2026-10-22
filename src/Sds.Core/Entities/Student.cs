using Sds.Core.Common;

namespace Sds.Core.Entities;

public class Student : BaseEntity
{
    public string StudentNo { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
}
