using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class OptikKayitYapilandirmasi : IEntityTypeConfiguration<OptikKayit>
{
    public void Configure(EntityTypeBuilder<OptikKayit> olusturucu)
    {
        olusturucu.ToTable("optical_records");
        olusturucu.HasKey(r => r.Id);
        olusturucu.Property(r => r.Id).ValueGeneratedNever();

        olusturucu.Property(r => r.HamOgrenciNo).IsRequired().HasMaxLength(50);
        olusturucu.Property(r => r.HamTamAd).IsRequired().HasMaxLength(200);
        olusturucu.Property(r => r.Kitapcik).HasMaxLength(5);
        olusturucu.Property(r => r.HamCevaplar).IsRequired().HasMaxLength(1000);
        olusturucu.Property(r => r.EslestirmeDurumu).HasConversion<string>().HasMaxLength(30);
        olusturucu.Property(r => r.Not).HasMaxLength(500);

        olusturucu.HasIndex(r => new { r.SinavDosyaId, r.SatirNumarasi }).IsUnique();
        olusturucu.HasIndex(r => r.SinavId);

        olusturucu.HasOne(r => r.SinavDosyasi)
            .WithMany()
            .HasForeignKey(r => r.SinavDosyaId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne<Sinav>()
            .WithMany()
            .HasForeignKey(r => r.SinavId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne<Ogrenci>()
            .WithMany()
            .HasForeignKey(r => r.OnerilenOgrenciId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class SinavSonucYapilandirmasi : IEntityTypeConfiguration<SinavSonucu>
{
    public void Configure(EntityTypeBuilder<SinavSonucu> olusturucu)
    {
        olusturucu.ToTable("exam_results");
        olusturucu.HasKey(r => r.Id);
        olusturucu.Property(r => r.Id).ValueGeneratedNever();

        olusturucu.Property(r => r.Katilim).HasConversion<string>().HasMaxLength(30);
        olusturucu.Property(r => r.Kitapcik).HasMaxLength(5);
        olusturucu.Property(r => r.HamPuan).HasPrecision(8, 2);
        olusturucu.Property(r => r.FinalPuani).HasPrecision(8, 2);

        olusturucu.HasIndex(r => new { r.SinavId, r.OgrenciId }).IsUnique();

        olusturucu.HasOne(r => r.Sinav)
            .WithMany(e => e.Sonuclar)
            .HasForeignKey(r => r.SinavId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne(r => r.Ogrenci)
            .WithMany()
            .HasForeignKey(r => r.OgrenciId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne(r => r.OptikKayit)
            .WithOne()
            .HasForeignKey<SinavSonucu>(r => r.OptikKayitId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class SinavCevapYapilandirmasi : IEntityTypeConfiguration<SinavCevabi>
{
    public void Configure(EntityTypeBuilder<SinavCevabi> olusturucu)
    {
        olusturucu.ToTable("exam_answers");
        olusturucu.HasKey(a => new { a.SinavSonucId, a.SinavSoruId });

        olusturucu.Property(a => a.VerilenSecenek).HasMaxLength(10);
        olusturucu.Property(a => a.Puan).HasPrecision(8, 4);

        olusturucu.HasOne(a => a.SinavSonucu)
            .WithMany(r => r.Cevaplar)
            .HasForeignKey(a => a.SinavSonucId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne(a => a.SinavSorusu)
            .WithMany()
            .HasForeignKey(a => a.SinavSoruId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class PuanDuzeltmeYapilandirmasi : IEntityTypeConfiguration<PuanDuzeltmesi>
{
    public void Configure(EntityTypeBuilder<PuanDuzeltmesi> olusturucu)
    {
        olusturucu.ToTable("score_adjustments");
        olusturucu.HasKey(a => a.Id);
        olusturucu.Property(a => a.Id).ValueGeneratedNever();

        olusturucu.Property(a => a.Cesit).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(a => a.Miktar).HasPrecision(8, 2);
        olusturucu.Property(a => a.Gerekce).IsRequired().HasMaxLength(500);

        olusturucu.HasOne(a => a.SinavSonucu)
            .WithMany(r => r.Duzeltmeler)
            .HasForeignKey(a => a.SinavSonucId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(a => a.OlusturanKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class SinavOgrenciYapilandirmasi : IEntityTypeConfiguration<SinavOgrencisi>
{
    public void Configure(EntityTypeBuilder<SinavOgrencisi> olusturucu)
    {
        olusturucu.ToTable("exam_students");
        olusturucu.HasKey(s => s.Id);
        olusturucu.Property(s => s.Id).ValueGeneratedNever();

        olusturucu.HasIndex(s => new { s.SinavId, s.OgrenciId }).IsUnique();

        olusturucu.HasOne(s => s.Sinav)
            .WithMany(e => e.Ogrenciler)
            .HasForeignKey(s => s.SinavId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne(s => s.Ogrenci)
            .WithMany()
            .HasForeignKey(s => s.OgrenciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
