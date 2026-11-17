using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class CourseInstructorConfiguration : IEntityTypeConfiguration<CourseInstructor>
{
    public void Configure(EntityTypeBuilder<CourseInstructor> builder)
    {
        builder.ToTable("course_instructors");
        builder.HasKey(ci => new { ci.CourseId, ci.UserId });
        builder.Property(ci => ci.Role).HasConversion<string>().HasMaxLength(20).HasDefaultValue(Sds.Core.Enums.CourseRole.Responsible);

        builder.HasOne(ci => ci.Course)
            .WithMany(c => c.Instructors)
            .HasForeignKey(ci => ci.CourseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ci => ci.User)
            .WithMany(u => u.CourseAssignments)
            .HasForeignKey(ci => ci.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
