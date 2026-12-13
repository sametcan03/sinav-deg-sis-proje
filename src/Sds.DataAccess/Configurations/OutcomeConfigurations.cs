using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class OgrenmeCiktiYapilandirmasi : IEntityTypeConfiguration<OgrenmeCiktisi>
{
    public void Configure(EntityTypeBuilder<OgrenmeCiktisi> olusturucu)
    {
        olusturucu.ToTable("learning_outcomes");
        olusturucu.HasKey(o => o.Id);
        olusturucu.Property(o => o.Id).ValueGeneratedNever();

        olusturucu.Property(o => o.Aciklama).IsRequired().HasMaxLength(1000);
        olusturucu.Property(o => o.Kaynak).HasConversion<string>().HasMaxLength(20);

        // Bir derste her numaranın tek güncel sürümü olur; eski sürümler aynı numarayı taşır.
        olusturucu.HasIndex(o => new { o.DersId, o.Numara }).IsUnique().HasFilter("yeni_surum_id IS NULL");
        olusturucu.Ignore(o => o.GuncelMi);

        olusturucu.HasOne(o => o.Ders)
            .WithMany()
            .HasForeignKey(o => o.DersId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SoruCiktiYapilandirmasi : IEntityTypeConfiguration<SoruCiktisi>
{
    public void Configure(EntityTypeBuilder<SoruCiktisi> olusturucu)
    {
        olusturucu.ToTable("question_outcomes");
        olusturucu.HasKey(q => new { q.SinavSoruId, q.OgrenmeCiktiId });

        olusturucu.Property(q => q.Durum).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(q => q.Kaynak).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(q => q.Guven).HasPrecision(4, 3);
        olusturucu.Property(q => q.Agirlik).HasPrecision(5, 2);
        olusturucu.Property(q => q.Dayanak).HasMaxLength(1000);
        olusturucu.Property(q => q.AiModeli).HasMaxLength(100);

        olusturucu.HasOne(q => q.SinavSorusu)
            .WithMany()
            .HasForeignKey(q => q.SinavSoruId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne(q => q.OgrenmeCiktisi)
            .WithMany()
            .HasForeignKey(q => q.OgrenmeCiktiId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(q => q.InceleyenKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
