using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class ExamAnalysisConfiguration : IEntityTypeConfiguration<ExamAnalysis>
{
    public void Configure(EntityTypeBuilder<ExamAnalysis> builder)
    {
        builder.ToTable("exam_analyses");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Content).IsRequired().HasColumnType("jsonb");
        builder.Property(a => a.AiModel).IsRequired().HasMaxLength(100);
        builder.HasIndex(a => new { a.ExamId, a.CreatedAt });

        builder.HasOne(a => a.Exam)
            .WithMany()
            .HasForeignKey(a => a.ExamId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(a => a.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
