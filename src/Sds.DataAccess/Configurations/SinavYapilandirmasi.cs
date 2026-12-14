using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class SinavYapilandirmasi : IEntityTypeConfiguration<Sinav>
{
    public void Configure(EntityTypeBuilder<Sinav> olusturucu)
    {
        olusturucu.ToTable("exams");
        olusturucu.HasKey(e => e.Id);
        olusturucu.Property(e => e.Id).ValueGeneratedNever();
        olusturucu.Property(e => e.CevapAnahtarSurumleri).HasColumnType("jsonb");

        olusturucu.Property(e => e.Ad).IsRequired().HasMaxLength(200);
        olusturucu.Property(e => e.Tur).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(e => e.Bicim).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(e => e.Durum).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(e => e.EnFazlaPuan).HasPrecision(6, 2);
        olusturucu.Property(e => e.ArsivBasvurusu).HasMaxLength(500);
        olusturucu.Property(e => e.GenelDegerlendirme).HasMaxLength(8000);

        olusturucu.HasOne(e => e.Ders)
            .WithMany(c => c.Sinavlar)
            .HasForeignKey(e => e.DersId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne(e => e.OptikSablon)
            .WithMany()
            .HasForeignKey(e => e.OptikSablonId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne(e => e.OlusturanKullanici)
            .WithMany()
            .HasForeignKey(e => e.OlusturanKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(e => e.KilitleyenKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(e => e.SilenKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
