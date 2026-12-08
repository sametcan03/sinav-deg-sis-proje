using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class ImprovementActionConfiguration : IEntityTypeConfiguration<ImprovementAction>
{
    public void Configure(EntityTypeBuilder<ImprovementAction> builder)
    {
        builder.ToTable("improvement_actions");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Source).IsRequired().HasMaxLength(20);
        builder.Property(a => a.Status).IsRequired().HasMaxLength(20);
        builder.Property(a => a.Text).IsRequired().HasMaxLength(2000);
        builder.Property(a => a.OriginalText).HasMaxLength(2000);
        builder.Property(a => a.Rationale).HasMaxLength(2000);
        builder.Property(a => a.QuestionNumbers).IsRequired().HasMaxLength(500);
        builder.Property(a => a.CitedRate).HasPrecision(5, 1);
        builder.Property(a => a.BaselineRate).HasPrecision(5, 1);
        builder.Property(a => a.RateKind).HasMaxLength(30);
        builder.Property(a => a.RateDetail).HasMaxLength(200);
        builder.Property(a => a.VerificationNote).HasMaxLength(1000);
        builder.Property(a => a.DecisionNote).HasMaxLength(2000);
        builder.Property(a => a.AiModel).HasMaxLength(100);
        builder.HasIndex(a => new { a.CourseId, a.Status });
        builder.HasOne(a => a.Exam).WithMany().HasForeignKey(a => a.ExamId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Course>().WithMany().HasForeignKey(a => a.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
