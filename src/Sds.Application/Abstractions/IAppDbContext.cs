using Microsoft.EntityFrameworkCore;
using Sds.Core.Entities;

namespace Sds.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<Faculty> Faculties { get; }
    DbSet<Department> Departments { get; }
    DbSet<User> Users { get; }
    DbSet<Course> Courses { get; }
    DbSet<CourseInstructor> CourseInstructors { get; }
    DbSet<Exam> Exams { get; }
    DbSet<ExamQuestion> ExamQuestions { get; }
    DbSet<OpticalTemplate> OpticalTemplates { get; }
    DbSet<AuditLog> AuditLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
