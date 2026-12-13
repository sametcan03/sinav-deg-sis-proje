using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class DogrulamaKoduYapilandirmasi : IEntityTypeConfiguration<DogrulamaKodu>
{
    public void Configure(EntityTypeBuilder<DogrulamaKodu> olusturucu)
    {
        olusturucu.ToTable("verification_codes");
        olusturucu.HasKey(c => c.Id);
        olusturucu.Property(c => c.Id).ValueGeneratedNever();
        olusturucu.Property(c => c.Amac).HasConversion<string>().HasMaxLength(20);
        olusturucu.Property(c => c.KodKarmasi).IsRequired().HasMaxLength(200);
        olusturucu.Property(c => c.BelirtecKarmasi).HasMaxLength(64);
        olusturucu.Property(c => c.IpAdresi).HasMaxLength(64);
        olusturucu.HasIndex(c => new { c.KullaniciId, c.OlusturmaZamani });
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
