using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class DersYapilandirmasi : IEntityTypeConfiguration<Ders>
{
    public void Configure(EntityTypeBuilder<Ders> olusturucu)
    {
        olusturucu.ToTable("courses", t => t.HasCheckConstraint("ck_dersler_vize_agirligi", "vize_agirligi BETWEEN 0 AND 100"));
        olusturucu.HasKey(c => c.Id);
        olusturucu.Property(c => c.Id).ValueGeneratedNever();

        olusturucu.Property(c => c.Kod).IsRequired().HasMaxLength(20);
        olusturucu.Property(c => c.Ad).IsRequired().HasMaxLength(200);

        olusturucu.Property(c => c.Kredi).HasPrecision(4, 1);
        olusturucu.Property(c => c.Akts).HasPrecision(4, 1);
        olusturucu.Property(c => c.DegerlendirmePlani).HasColumnType("jsonb");
        olusturucu.Property(c => c.RaporDurumu).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(c => c.RevizyonNotu).HasMaxLength(2000);

        olusturucu.HasIndex(c => new { c.Kod, c.AkademikDonemId }).IsUnique();

        olusturucu.HasOne(c => c.AkademikDonem)
            .WithMany(t => t.Dersler)
            .HasForeignKey(c => c.AkademikDonemId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne(c => c.Bolum)
            .WithMany()
            .HasForeignKey(c => c.BolumId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(c => c.SilenKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
