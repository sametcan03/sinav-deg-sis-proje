using Microsoft.EntityFrameworkCore;
using Sds.Core.Entities;

namespace Sds.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<Faculty> Faculties { get; }
    DbSet<Department> Departments { get; }
    DbSet<User> Users { get; }
    DbSet<PasswordResetRequest> PasswordResetRequests { get; }
    DbSet<AcademicTerm> AcademicTerms { get; }
    DbSet<GradingRuleSet> GradingRuleSets { get; }
    DbSet<Course> Courses { get; }
    DbSet<CourseInstructor> CourseInstructors { get; }
    DbSet<Exam> Exams { get; }
    DbSet<ExamQuestion> ExamQuestions { get; }
    DbSet<OpticalTemplate> OpticalTemplates { get; }
    DbSet<AnswerKey> AnswerKeys { get; }
    DbSet<AnswerKeyItem> AnswerKeyItems { get; }
    DbSet<BookletQuestionMap> BookletQuestionMaps { get; }
    DbSet<ExamFile> ExamFiles { get; }
    DbSet<ExamFileContent> ExamFileContents { get; }
    DbSet<OpticalRecord> OpticalRecords { get; }
    DbSet<Student> Students { get; }
    DbSet<ExamStudent> ExamStudents { get; }
    DbSet<ExamResult> ExamResults { get; }
    DbSet<ExamAnswer> ExamAnswers { get; }
    DbSet<ScoreAdjustment> ScoreAdjustments { get; }
    DbSet<ScoreChange> ScoreChanges { get; }
    DbSet<ImprovementAction> ImprovementActions { get; }
    DbSet<VersionSnapshot> VersionSnapshots { get; }
    DbSet<LearningOutcome> LearningOutcomes { get; }
    DbSet<QuestionOutcome> QuestionOutcomes { get; }
    DbSet<ExamAnalysis> ExamAnalyses { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<CourseStudentFailure> CourseStudentFailures { get; }
    DbSet<PasswordResetCode> PasswordResetCodes { get; }
    DbSet<ApprovalRequest> ApprovalRequests { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
