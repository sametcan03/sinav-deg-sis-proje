using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class AnswerKeyConfiguration : IEntityTypeConfiguration<AnswerKey>
{
    public void Configure(EntityTypeBuilder<AnswerKey> builder)
    {
        builder.ToTable("answer_keys");
        builder.HasKey(k => k.Id);
        builder.Property(k => k.Id).ValueGeneratedNever();

        builder.Property(k => k.Booklet).IsRequired().HasMaxLength(5);
        builder.HasIndex(k => new { k.ExamId, k.Booklet }).IsUnique();

        builder.HasOne(k => k.Exam)
            .WithMany(e => e.AnswerKeys)
            .HasForeignKey(k => k.ExamId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class AnswerKeyItemConfiguration : IEntityTypeConfiguration<AnswerKeyItem>
{
    public void Configure(EntityTypeBuilder<AnswerKeyItem> builder)
    {
        builder.ToTable("answer_key_items");
        builder.HasKey(i => new { i.AnswerKeyId, i.Position });

        builder.Property(i => i.CorrectOptions).IsRequired().HasMaxLength(10);

        builder.HasOne(i => i.AnswerKey)
            .WithMany(k => k.Items)
            .HasForeignKey(i => i.AnswerKeyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class BookletQuestionMapConfiguration : IEntityTypeConfiguration<BookletQuestionMap>
{
    public void Configure(EntityTypeBuilder<BookletQuestionMap> builder)
    {
        builder.ToTable("booklet_question_maps");
        builder.HasKey(m => new { m.ExamId, m.Booklet, m.Position });

        builder.Property(m => m.Booklet).IsRequired().HasMaxLength(5);

        builder.HasOne<Exam>()
            .WithMany()
            .HasForeignKey(m => m.ExamId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
