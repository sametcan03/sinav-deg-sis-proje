using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("courses", t => t.HasCheckConstraint("ck_dersler_vize_agirligi", "vize_agirligi BETWEEN 0 AND 100"));
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Code).IsRequired().HasMaxLength(20);
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);

        builder.Property(c => c.Credit).HasPrecision(4, 1);
        builder.Property(c => c.Ects).HasPrecision(4, 1);
        builder.Property(c => c.AssessmentPlan).HasColumnType("jsonb");

        builder.HasIndex(c => new { c.Code, c.AcademicTermId }).IsUnique();

        builder.HasOne(c => c.AcademicTerm)
            .WithMany(t => t.Courses)
            .HasForeignKey(c => c.AcademicTermId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.Department)
            .WithMany()
            .HasForeignKey(c => c.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(c => c.DeletedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
