using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class ExamFileConfiguration : IEntityTypeConfiguration<ExamFile>
{
    public void Configure(EntityTypeBuilder<ExamFile> builder)
    {
        builder.ToTable("exam_files");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(f => f.OriginalFileName).IsRequired().HasMaxLength(255);
        builder.Property(f => f.ContentType).IsRequired().HasMaxLength(100);
        builder.Property(f => f.Sha256).IsRequired().HasMaxLength(64);
        builder.Property(f => f.Encoding).HasMaxLength(50);

        builder.HasIndex(f => new { f.ExamId, f.Kind, f.Sha256 }).IsUnique();

        builder.HasOne(f => f.Exam)
            .WithMany(e => e.Files)
            .HasForeignKey(f => f.ExamId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(f => f.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ExamFileContentConfiguration : IEntityTypeConfiguration<ExamFileContent>
{
    public void Configure(EntityTypeBuilder<ExamFileContent> builder)
    {
        builder.ToTable("exam_file_contents");
        builder.HasKey(c => c.ExamFileId);
        builder.Property(c => c.Data).IsRequired();

        builder.HasOne(c => c.ExamFile)
            .WithOne(f => f.Content)
            .HasForeignKey<ExamFileContent>(c => c.ExamFileId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
