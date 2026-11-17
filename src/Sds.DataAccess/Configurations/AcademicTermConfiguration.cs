using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class AcademicTermConfiguration : IEntityTypeConfiguration<AcademicTerm>
{
    public void Configure(EntityTypeBuilder<AcademicTerm> builder)
    {
        builder.ToTable("academic_terms");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.Year).IsRequired().HasMaxLength(9);
        builder.Property(t => t.Season).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasIndex(t => new { t.FacultyId, t.Year, t.Season }).IsUnique();

        builder.HasOne(t => t.GradingRuleSet)
            .WithMany()
            .HasForeignKey(t => t.GradingRuleSetId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Faculty)
            .WithMany()
            .HasForeignKey(t => t.FacultyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
