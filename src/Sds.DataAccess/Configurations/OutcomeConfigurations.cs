using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class LearningOutcomeConfiguration : IEntityTypeConfiguration<LearningOutcome>
{
    public void Configure(EntityTypeBuilder<LearningOutcome> builder)
    {
        builder.ToTable("learning_outcomes");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.Property(o => o.Description).IsRequired().HasMaxLength(1000);
        builder.Property(o => o.Source).HasConversion<string>().HasMaxLength(20);

        // Bir derste her numaranın tek güncel sürümü olur; eski sürümler aynı numarayı taşır.
        builder.HasIndex(o => new { o.CourseId, o.Number }).IsUnique().HasFilter("yeni_surum_id IS NULL");
        builder.Ignore(o => o.IsCurrent);

        builder.HasOne(o => o.Course)
            .WithMany()
            .HasForeignKey(o => o.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class QuestionOutcomeConfiguration : IEntityTypeConfiguration<QuestionOutcome>
{
    public void Configure(EntityTypeBuilder<QuestionOutcome> builder)
    {
        builder.ToTable("question_outcomes");
        builder.HasKey(q => new { q.ExamQuestionId, q.LearningOutcomeId });

        builder.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(q => q.Source).HasConversion<string>().HasMaxLength(20);
        builder.Property(q => q.Confidence).HasPrecision(4, 3);
        builder.Property(q => q.Weight).HasPrecision(5, 2);
        builder.Property(q => q.Rationale).HasMaxLength(1000);
        builder.Property(q => q.AiModel).HasMaxLength(100);

        builder.HasOne(q => q.ExamQuestion)
            .WithMany()
            .HasForeignKey(q => q.ExamQuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(q => q.LearningOutcome)
            .WithMany()
            .HasForeignKey(q => q.LearningOutcomeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(q => q.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
