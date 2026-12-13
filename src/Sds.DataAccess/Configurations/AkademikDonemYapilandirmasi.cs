using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class AkademikDonemYapilandirmasi : IEntityTypeConfiguration<AkademikDonem>
{
    public void Configure(EntityTypeBuilder<AkademikDonem> olusturucu)
    {
        olusturucu.ToTable("academic_terms");
        olusturucu.HasKey(t => t.Id);
        olusturucu.Property(t => t.Id).ValueGeneratedNever();

        olusturucu.Property(t => t.Yil).IsRequired().HasMaxLength(9);
        olusturucu.Property(t => t.Sezon).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(t => t.Durum).HasConversion<string>().HasMaxLength(20);

        olusturucu.HasIndex(t => new { t.FakulteId, t.Yil, t.Sezon }).IsUnique();

        olusturucu.HasOne(t => t.NotlandirmaKuralSeti)
            .WithMany()
            .HasForeignKey(t => t.NotlandirmaKuralSetId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne(t => t.Fakulte)
            .WithMany()
            .HasForeignKey(t => t.FakulteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
