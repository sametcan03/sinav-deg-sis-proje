using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class User : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string StaffNumber { get; set; } = string.Empty;
    public UserRoles Roles { get; set; } = UserRoles.Instructor;
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; } = true;

    /// <summary>Her kullanıcı bir bölüme bağlıdır; fakültesi bölümünden gelir (Dekanlık kapsamı da buradan).</summary>
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public DateTime? LastLoginAt { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntil { get; set; }

    public ICollection<CourseInstructor> CourseAssignments { get; set; } = new List<CourseInstructor>();
}
