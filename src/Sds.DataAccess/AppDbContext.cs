using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;

namespace Sds.DataAccess;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PasswordResetRequest> PasswordResetRequests => Set<PasswordResetRequest>();
    public DbSet<AcademicTerm> AcademicTerms => Set<AcademicTerm>();
    public DbSet<GradingRuleSet> GradingRuleSets => Set<GradingRuleSet>();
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
    public DbSet<ExamStudent> ExamStudents => Set<ExamStudent>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<ExamAnswer> ExamAnswers => Set<ExamAnswer>();
    public DbSet<ScoreAdjustment> ScoreAdjustments => Set<ScoreAdjustment>();
    public DbSet<LearningOutcome> LearningOutcomes => Set<LearningOutcome>();
    public DbSet<QuestionOutcome> QuestionOutcomes => Set<QuestionOutcome>();
    public DbSet<ExamAnalysis> ExamAnalyses => Set<ExamAnalysis>();
    public DbSet<ScoreChange> ScoreChanges => Set<ScoreChange>();
    public DbSet<ImprovementAction> ImprovementActions => Set<ImprovementAction>();
    public DbSet<VersionSnapshot> VersionSnapshots => Set<VersionSnapshot>();
    public DbSet<CourseStudentFailure> CourseStudentFailures => Set<CourseStudentFailure>();
    public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();
    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (DbUpdateException ex) when (Translate(ex) is { } appException)
        {
            throw appException;
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException ex) when (Translate(ex) is { } appException)
        {
            throw appException;
        }
    }

    /// <summary>
    /// Veritabanı kısıt ihlallerini iş katmanının hata tiplerine çevirir.
    /// Böylece üst katmanlar PostgreSQL'e özgü hata kodlarını bilmek zorunda kalmaz.
    /// </summary>
    private static AppException? Translate(DbUpdateException ex) => ex.InnerException switch
    {
        PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } =>
            new ConflictException("Bu değer zaten kayıtlı."),
        PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } =>
            new ConflictException("Kayıt başka kayıtlarla ilişkili olduğu için işlem yapılamadı."),
        _ => null
    };

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        modelBuilder.Entity<Course>().HasQueryFilter(c => !c.IsDeleted);
        modelBuilder.Entity<Exam>().HasQueryFilter(e => !e.IsDeleted && !e.Course.IsDeleted);
        modelBuilder.Entity<CourseInstructor>().HasQueryFilter(ci => !ci.Course.IsDeleted);
        modelBuilder.Entity<ExamResult>().HasQueryFilter(r => !r.Exam.IsDeleted && !r.Exam.Course.IsDeleted);
        modelBuilder.Entity<ExamStudent>().HasQueryFilter(s => !s.Exam.IsDeleted && !s.Exam.Course.IsDeleted);
        modelBuilder.Entity<ExamAnalysis>().HasQueryFilter(a => !a.Exam.IsDeleted && !a.Exam.Course.IsDeleted);

        // Tablo ve sütunların Türkçe adları en sonda uygulanır.
        TurkishNames.Apply(modelBuilder);
    }
}
