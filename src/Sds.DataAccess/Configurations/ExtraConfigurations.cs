using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class DersOgrenciBasarisizlikYapilandirmasi : IEntityTypeConfiguration<DersOgrenciBasarisizligi>
{
    public void Configure(EntityTypeBuilder<DersOgrenciBasarisizligi> olusturucu)
    {
        olusturucu.ToTable("course_student_failures");
        olusturucu.HasKey(f => f.Id);
        olusturucu.Property(f => f.Id).ValueGeneratedNever();
        olusturucu.Property(f => f.Cesit).HasConversion<string>().HasMaxLength(30);
        olusturucu.Property(f => f.Not).HasMaxLength(500);
        olusturucu.Property(f => f.Kaynak).IsRequired().HasMaxLength(50);
        olusturucu.HasIndex(f => new { f.DersId, f.OgrenciId }).IsUnique();
        olusturucu.HasOne(f => f.Ders).WithMany().HasForeignKey(f => f.DersId).OnDelete(DeleteBehavior.Cascade);
        olusturucu.HasOne(f => f.Ogrenci).WithMany().HasForeignKey(f => f.OgrenciId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SifreSifirlamaKodYapilandirmasi : IEntityTypeConfiguration<SifreSifirlamaKodu>
{
    public void Configure(EntityTypeBuilder<SifreSifirlamaKodu> olusturucu)
    {
        olusturucu.ToTable("password_reset_codes");
        olusturucu.HasKey(c => c.Id);
        olusturucu.Property(c => c.Id).ValueGeneratedNever();
        olusturucu.Property(c => c.KodKarmasi).IsRequired().HasMaxLength(200);
        olusturucu.HasIndex(c => c.KullaniciId);
        olusturucu.HasOne(c => c.Kullanici).WithMany().HasForeignKey(c => c.KullaniciId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class OnayIstekYapilandirmasi : IEntityTypeConfiguration<OnayIstegi>
{
    public void Configure(EntityTypeBuilder<OnayIstegi> olusturucu)
    {
        olusturucu.ToTable("approval_requests");
        olusturucu.HasKey(r => r.Id);
        olusturucu.Property(r => r.Id).ValueGeneratedNever();
        olusturucu.Property(r => r.Cesit).HasConversion<string>().HasMaxLength(40);
        olusturucu.Property(r => r.Durum).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(r => r.Baslik).IsRequired().HasMaxLength(300);
        olusturucu.Property(r => r.Yuk).IsRequired().HasColumnType("jsonb");
        olusturucu.Property(r => r.IstekNotu).HasMaxLength(1000);
        olusturucu.Property(r => r.RetGerekcesi).HasMaxLength(1000);
        olusturucu.HasIndex(r => new { r.Durum, r.BolumId });
        olusturucu.HasIndex(r => new { r.Durum, r.FakulteId });
        olusturucu.HasIndex(r => r.IsteyenKullaniciId);
        olusturucu.HasOne(r => r.IsteyenKullanici).WithMany().HasForeignKey(r => r.IsteyenKullaniciId).OnDelete(DeleteBehavior.Restrict);
    }
}
