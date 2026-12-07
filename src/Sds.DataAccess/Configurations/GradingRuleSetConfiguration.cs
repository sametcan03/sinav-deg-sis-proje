using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class GradingRuleSetConfiguration : IEntityTypeConfiguration<GradingRuleSet>
{
    public void Configure(EntityTypeBuilder<GradingRuleSet> builder)
    {
        builder.ToTable("grading_rule_sets", t =>
        {
            t.HasCheckConstraint("ck_not_kurallari_esikler", "oc_yetersiz_esigi < oc_yeterli_esigi");
            t.HasCheckConstraint("ck_not_kurallari_vize_agirligi", "varsayilan_vize_agirligi BETWEEN 0 AND 100");
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Note).IsRequired().HasMaxLength(500);
        builder.Property(r => r.LetterGrades).IsRequired().HasColumnType("jsonb");
        builder.Property(r => r.DefaultAssessmentPlan).HasColumnType("jsonb");
        builder.Property(r => r.PassingLetter).IsRequired().HasMaxLength(4);
        builder.Property(r => r.PassingScore).HasPrecision(5, 2);
        builder.Property(r => r.MinFinalScore).HasPrecision(5, 2);
        builder.Property(r => r.OutcomeWeakThreshold).HasPrecision(5, 2);
        builder.Property(r => r.OutcomeGoodThreshold).HasPrecision(5, 2);

        builder.HasIndex(r => new { r.FacultyId, r.Version }).IsUnique();

        builder.HasOne(r => r.Faculty)
            .WithMany()
            .HasForeignKey(r => r.FacultyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(r => r.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
