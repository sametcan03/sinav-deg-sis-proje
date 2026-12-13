using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class DersOgretimElemaniYapilandirmasi : IEntityTypeConfiguration<DersOgretimElemani>
{
    public void Configure(EntityTypeBuilder<DersOgretimElemani> olusturucu)
    {
        olusturucu.ToTable("course_instructors");
        olusturucu.HasKey(ci => new { ci.DersId, ci.KullaniciId });
        olusturucu.Property(ci => ci.Rol).HasConversion<string>().HasMaxLength(20).HasDefaultValue(Sds.Core.Enums.DersRolu.Sorumlu);

        olusturucu.HasOne(ci => ci.Ders)
            .WithMany(c => c.OgretimElemanlari)
            .HasForeignKey(ci => ci.DersId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne(ci => ci.Kullanici)
            .WithMany(u => u.DersAtamalari)
            .HasForeignKey(ci => ci.KullaniciId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
