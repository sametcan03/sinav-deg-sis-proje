using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class SifreSifirlamaIstekYapilandirmasi : IEntityTypeConfiguration<SifreSifirlamaIstegi>
{
    public void Configure(EntityTypeBuilder<SifreSifirlamaIstegi> olusturucu)
    {
        olusturucu.ToTable("password_reset_requests");
        olusturucu.HasKey(r => r.Id);
        olusturucu.Property(r => r.Id).ValueGeneratedNever();

        olusturucu.Property(r => r.Durum).HasConversion<string>().HasMaxLength(20);

        olusturucu.HasOne(r => r.Kullanici)
            .WithMany()
            .HasForeignKey(r => r.KullaniciId)
            .OnDelete(DeleteBehavior.Cascade);

        olusturucu.HasOne(r => r.CozenKullanici)
            .WithMany()
            .HasForeignKey(r => r.CozenKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
