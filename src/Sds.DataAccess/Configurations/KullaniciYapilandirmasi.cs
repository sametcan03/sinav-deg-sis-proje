using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class KullaniciYapilandirmasi : IEntityTypeConfiguration<Kullanici>
{
    public void Configure(EntityTypeBuilder<Kullanici> olusturucu)
    {
        olusturucu.ToTable("users");
        olusturucu.HasKey(u => u.Id);
        olusturucu.Property(u => u.Id).ValueGeneratedNever();

        olusturucu.Property(u => u.Eposta).IsRequired().HasMaxLength(256);
        olusturucu.HasIndex(u => u.Eposta).IsUnique();

        olusturucu.Property(u => u.SifreKarmasi).IsRequired().HasMaxLength(512);
        olusturucu.Property(u => u.GuvenlikDamgasi).IsRequired().HasMaxLength(64);
        olusturucu.Property(u => u.TamAd).IsRequired().HasMaxLength(200);
        olusturucu.Property(u => u.KadroNumarasi).IsRequired().HasMaxLength(50);

        olusturucu.HasOne(u => u.Bolum)
            .WithMany()
            .HasForeignKey(u => u.BolumId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
