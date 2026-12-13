using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class SinavSoruYapilandirmasi : IEntityTypeConfiguration<SinavSorusu>
{
    public void Configure(EntityTypeBuilder<SinavSorusu> olusturucu)
    {
        olusturucu.ToTable("exam_questions");
        olusturucu.HasKey(q => q.Id);
        olusturucu.Property(q => q.Id).ValueGeneratedNever();

        olusturucu.Property(q => q.EnFazlaSkorlar).HasPrecision(8, 4);
        olusturucu.Property(q => q.Metin).HasColumnType("text");
        olusturucu.Property(q => q.Konu).HasMaxLength(200);

        olusturucu.HasIndex(q => new { q.SinavId, q.Numara }).IsUnique();

        olusturucu.HasOne(q => q.Sinav)
            .WithMany(e => e.Sorular)
            .HasForeignKey(q => q.SinavId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
