using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Core.Entities;

namespace Sds.DataAccess;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PasswordResetRequest> PasswordResetRequests => Set<PasswordResetRequest>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseInstructor> CourseInstructors => Set<CourseInstructor>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Student> Students => Set<Student>();
    public DbSet<OpticalTemplate> OpticalTemplates => Set<OpticalTemplate>();
    public DbSet<ExamFile> ExamFiles => Set<ExamFile>();
    public DbSet<ExamFileContent> ExamFileContents => Set<ExamFileContent>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<AnswerKey> AnswerKeys => Set<AnswerKey>();
    public DbSet<AnswerKeyItem> AnswerKeyItems => Set<AnswerKeyItem>();
    public DbSet<BookletQuestionMap> BookletQuestionMaps => Set<BookletQuestionMap>();
    public DbSet<OpticalRecord> OpticalRecords => Set<OpticalRecord>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<ExamAnswer> ExamAnswers => Set<ExamAnswer>();
    public DbSet<ScoreAdjustment> ScoreAdjustments => Set<ScoreAdjustment>();
    public DbSet<LearningOutcome> LearningOutcomes => Set<LearningOutcome>();
    public DbSet<QuestionOutcome> QuestionOutcomes => Set<QuestionOutcome>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        modelBuilder.Entity<Course>().HasQueryFilter(c => !c.IsDeleted);
        modelBuilder.Entity<Exam>().HasQueryFilter(e => !e.IsDeleted && !e.Course.IsDeleted);
        modelBuilder.Entity<CourseInstructor>().HasQueryFilter(ci => !ci.Course.IsDeleted);
        modelBuilder.Entity<ExamResult>().HasQueryFilter(r => !r.Exam.IsDeleted && !r.Exam.Course.IsDeleted);
    }
}
