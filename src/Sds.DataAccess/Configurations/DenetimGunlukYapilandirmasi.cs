using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class DenetimGunlukYapilandirmasi : IEntityTypeConfiguration<DenetimGunlugu>
{
    public void Configure(EntityTypeBuilder<DenetimGunlugu> olusturucu)
    {
        olusturucu.ToTable("audit_logs");
        olusturucu.HasKey(a => a.Id);
        olusturucu.Property(a => a.Id).ValueGeneratedOnAdd();

        olusturucu.Property(a => a.KullaniciEpostasi).IsRequired().HasMaxLength(256);
        olusturucu.Property(a => a.Islem).IsRequired().HasMaxLength(50);
        olusturucu.Property(a => a.VarlikTuru).IsRequired().HasMaxLength(100);
        olusturucu.Property(a => a.VarlikId).HasMaxLength(100);
        olusturucu.Property(a => a.Ozet).HasMaxLength(500);
        olusturucu.Property(a => a.IpAdresi).HasMaxLength(64);
        olusturucu.Property(a => a.EskiDegerler).HasColumnType("jsonb");
        olusturucu.Property(a => a.YeniDegerler).HasColumnType("jsonb");

        olusturucu.HasIndex(a => a.GerceklesmeZamani);
        olusturucu.HasIndex(a => a.KullaniciId);
        olusturucu.HasIndex(a => new { a.VarlikTuru, a.VarlikId });
    }
}
