using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class SinavAnalizYapilandirmasi : IEntityTypeConfiguration<SinavAnalizi>
{
    public void Configure(EntityTypeBuilder<SinavAnalizi> olusturucu)
    {
        olusturucu.ToTable("exam_analyses");
        olusturucu.HasKey(a => a.Id);
        olusturucu.Property(a => a.Id).ValueGeneratedNever();

        olusturucu.Property(a => a.Icerik).IsRequired().HasColumnType("jsonb");
        olusturucu.Property(a => a.AiModeli).IsRequired().HasMaxLength(100);
        olusturucu.HasIndex(a => new { a.SinavId, a.OlusturmaZamani });

        olusturucu.HasOne(a => a.Sinav)
            .WithMany()
            .HasForeignKey(a => a.SinavId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(a => a.OlusturanKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
