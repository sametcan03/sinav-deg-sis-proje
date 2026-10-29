using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class OpticalRecordConfiguration : IEntityTypeConfiguration<OpticalRecord>
{
    public void Configure(EntityTypeBuilder<OpticalRecord> builder)
    {
        builder.ToTable("optical_records");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.RawStudentNo).IsRequired().HasMaxLength(50);
        builder.Property(r => r.RawFullName).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Booklet).HasMaxLength(5);
        builder.Property(r => r.RawAnswers).IsRequired().HasMaxLength(1000);
        builder.Property(r => r.MatchStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(r => r.Note).HasMaxLength(500);

        builder.HasIndex(r => new { r.ExamFileId, r.RowNumber }).IsUnique();
        builder.HasIndex(r => r.ExamId);

        builder.HasOne(r => r.ExamFile)
            .WithMany()
            .HasForeignKey(r => r.ExamFileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Exam>()
            .WithMany()
            .HasForeignKey(r => r.ExamId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Student>()
            .WithMany()
            .HasForeignKey(r => r.SuggestedStudentId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class ExamResultConfiguration : IEntityTypeConfiguration<ExamResult>
{
    public void Configure(EntityTypeBuilder<ExamResult> builder)
    {
        builder.ToTable("exam_results");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Attendance).HasConversion<string>().HasMaxLength(30);
        builder.Property(r => r.Booklet).HasMaxLength(5);
        builder.Property(r => r.RawScore).HasPrecision(8, 2);
        builder.Property(r => r.FinalScore).HasPrecision(8, 2);

        builder.HasIndex(r => new { r.ExamId, r.StudentId }).IsUnique();

        builder.HasOne(r => r.Exam)
            .WithMany(e => e.Results)
            .HasForeignKey(r => r.ExamId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.Student)
            .WithMany()
            .HasForeignKey(r => r.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.OpticalRecord)
            .WithOne()
            .HasForeignKey<ExamResult>(r => r.OpticalRecordId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class ExamAnswerConfiguration : IEntityTypeConfiguration<ExamAnswer>
{
    public void Configure(EntityTypeBuilder<ExamAnswer> builder)
    {
        builder.ToTable("exam_answers");
        builder.HasKey(a => new { a.ExamResultId, a.ExamQuestionId });

        builder.Property(a => a.GivenOption).HasMaxLength(10);
        builder.Property(a => a.Score).HasPrecision(8, 4);

        builder.HasOne(a => a.ExamResult)
            .WithMany(r => r.Answers)
            .HasForeignKey(a => a.ExamResultId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.ExamQuestion)
            .WithMany()
            .HasForeignKey(a => a.ExamQuestionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ScoreAdjustmentConfiguration : IEntityTypeConfiguration<ScoreAdjustment>
{
    public void Configure(EntityTypeBuilder<ScoreAdjustment> builder)
    {
        builder.ToTable("score_adjustments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Amount).HasPrecision(8, 2);
        builder.Property(a => a.Reason).IsRequired().HasMaxLength(500);

        builder.HasOne(a => a.ExamResult)
            .WithMany(r => r.Adjustments)
            .HasForeignKey(a => a.ExamResultId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(a => a.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ExamStudentConfiguration : IEntityTypeConfiguration<ExamStudent>
{
    public void Configure(EntityTypeBuilder<ExamStudent> builder)
    {
        builder.ToTable("exam_students");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.HasIndex(s => new { s.ExamId, s.StudentId }).IsUnique();

        builder.HasOne(s => s.Exam)
            .WithMany(e => e.Students)
            .HasForeignKey(s => s.ExamId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.Student)
            .WithMany()
            .HasForeignKey(s => s.StudentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
