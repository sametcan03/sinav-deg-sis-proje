using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class ScoreChangeConfiguration : IEntityTypeConfiguration<ScoreChange>
{
    public void Configure(EntityTypeBuilder<ScoreChange> builder)
    {
        builder.ToTable("score_changes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.OldScore).HasPrecision(8, 2);
        builder.Property(c => c.NewScore).HasPrecision(8, 2);
        builder.Property(c => c.Reason).HasMaxLength(500);
        builder.HasIndex(c => new { c.ExamId, c.StudentId });
        builder.HasOne(c => c.Exam).WithMany().HasForeignKey(c => c.ExamId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Student).WithMany().HasForeignKey(c => c.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VersionSnapshotConfiguration : IEntityTypeConfiguration<VersionSnapshot>
{
    public void Configure(EntityTypeBuilder<VersionSnapshot> builder)
    {
        builder.ToTable("version_snapshots");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Kind).IsRequired().HasMaxLength(30);
        builder.Property(v => v.Label).IsRequired().HasMaxLength(10);
        builder.Property(v => v.Content).IsRequired().HasColumnType("jsonb");
        builder.HasIndex(v => new { v.Kind, v.OwnerId, v.Label, v.Version }).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(v => v.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
