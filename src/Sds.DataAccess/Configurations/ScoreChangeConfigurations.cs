using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class PuanDegisiklikYapilandirmasi : IEntityTypeConfiguration<PuanDegisikligi>
{
    public void Configure(EntityTypeBuilder<PuanDegisikligi> olusturucu)
    {
        olusturucu.ToTable("score_changes");
        olusturucu.HasKey(c => c.Id);
        olusturucu.Property(c => c.Id).ValueGeneratedNever();
        olusturucu.Property(c => c.EskiPuan).HasPrecision(8, 2);
        olusturucu.Property(c => c.YeniPuan).HasPrecision(8, 2);
        olusturucu.Property(c => c.Gerekce).HasMaxLength(500);
        olusturucu.HasIndex(c => new { c.SinavId, c.OgrenciId });
        olusturucu.HasOne(c => c.Sinav).WithMany().HasForeignKey(c => c.SinavId).OnDelete(DeleteBehavior.Cascade);
        olusturucu.HasOne(c => c.Ogrenci).WithMany().HasForeignKey(c => c.OgrenciId).OnDelete(DeleteBehavior.Restrict);
        olusturucu.HasOne<Kullanici>().WithMany().HasForeignKey(c => c.DegistirenKullaniciId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SurumAnlikYapilandirmasi : IEntityTypeConfiguration<SurumAnligi>
{
    public void Configure(EntityTypeBuilder<SurumAnligi> olusturucu)
    {
        olusturucu.ToTable("version_snapshots");
        olusturucu.HasKey(v => v.Id);
        olusturucu.Property(v => v.Id).ValueGeneratedNever();
        olusturucu.Property(v => v.Cesit).IsRequired().HasMaxLength(30);
        olusturucu.Property(v => v.Etiket).IsRequired().HasMaxLength(10);
        olusturucu.Property(v => v.Icerik).IsRequired().HasColumnType("jsonb");
        olusturucu.HasIndex(v => new { v.Cesit, v.SahipId, v.Etiket, v.Surum }).IsUnique();
        olusturucu.HasOne<Kullanici>().WithMany().HasForeignKey(v => v.OlusturanKullaniciId).OnDelete(DeleteBehavior.Restrict);
    }
}
