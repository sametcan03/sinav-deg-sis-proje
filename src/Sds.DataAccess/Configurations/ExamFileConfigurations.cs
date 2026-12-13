using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class SinavDosyaYapilandirmasi : IEntityTypeConfiguration<SinavDosyasi>
{
    public void Configure(EntityTypeBuilder<SinavDosyasi> olusturucu)
    {
        olusturucu.ToTable("exam_files");
        olusturucu.HasKey(f => f.Id);
        olusturucu.Property(f => f.Id).ValueGeneratedNever();

        olusturucu.Property(f => f.Cesit).HasConversion<string>().HasMaxLength(30);
        olusturucu.Property(f => f.AsilDosyaAdi).IsRequired().HasMaxLength(255);
        olusturucu.Property(f => f.IcerikTuru).IsRequired().HasMaxLength(100);
        olusturucu.Property(f => f.Sha256).IsRequired().HasMaxLength(64);
        olusturucu.Property(f => f.Kodlama).HasMaxLength(50);

        olusturucu.HasIndex(f => new { f.SinavId, f.Cesit, f.Sha256 }).IsUnique();

        olusturucu.HasOne(f => f.Sinav)
            .WithMany(e => e.Dosyalar)
            .HasForeignKey(f => f.SinavId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(f => f.YukleyenKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SinavDosyaIcerikYapilandirmasi : IEntityTypeConfiguration<SinavDosyaIcerigi>
{
    public void Configure(EntityTypeBuilder<SinavDosyaIcerigi> olusturucu)
    {
        olusturucu.ToTable("exam_file_contents");
        olusturucu.HasKey(c => c.SinavDosyaId);
        olusturucu.Property(c => c.Veri).IsRequired();

        olusturucu.HasOne(c => c.SinavDosyasi)
            .WithOne(f => f.Icerik)
            .HasForeignKey<SinavDosyaIcerigi>(c => c.SinavDosyaId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
