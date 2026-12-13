using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class IyilestirmeIslemYapilandirmasi : IEntityTypeConfiguration<IyilestirmeIslemi>
{
    public void Configure(EntityTypeBuilder<IyilestirmeIslemi> olusturucu)
    {
        olusturucu.ToTable("improvement_actions");
        olusturucu.HasKey(a => a.Id);
        olusturucu.Property(a => a.Id).ValueGeneratedNever();
        olusturucu.Property(a => a.Kaynak).IsRequired().HasMaxLength(20);
        olusturucu.Property(a => a.Durum).IsRequired().HasMaxLength(20);
        olusturucu.Property(a => a.Metin).IsRequired().HasMaxLength(2000);
        olusturucu.Property(a => a.AsilMetin).HasMaxLength(2000);
        olusturucu.Property(a => a.Dayanak).HasMaxLength(2000);
        olusturucu.Property(a => a.SoruNumaralari).IsRequired().HasMaxLength(500);
        olusturucu.Property(a => a.BelirtilenOran).HasPrecision(5, 1);
        olusturucu.Property(a => a.TabanOrani).HasPrecision(5, 1);
        olusturucu.Property(a => a.OranCesiti).HasMaxLength(30);
        olusturucu.Property(a => a.OranAyrintisi).HasMaxLength(200);
        olusturucu.Property(a => a.DogrulamaNotu).HasMaxLength(1000);
        olusturucu.Property(a => a.KararNotu).HasMaxLength(2000);
        olusturucu.Property(a => a.AiModeli).HasMaxLength(100);
        olusturucu.HasIndex(a => new { a.DersId, a.Durum });
        olusturucu.HasOne(a => a.Sinav).WithMany().HasForeignKey(a => a.SinavId).OnDelete(DeleteBehavior.Cascade);
        olusturucu.HasOne<Ders>().WithMany().HasForeignKey(a => a.DersId).OnDelete(DeleteBehavior.Restrict);
        olusturucu.HasOne<Kullanici>().WithMany().HasForeignKey(a => a.OlusturanKullaniciId).OnDelete(DeleteBehavior.Restrict);
        olusturucu.HasOne<Kullanici>().WithMany().HasForeignKey(a => a.KararVerenKullaniciId).OnDelete(DeleteBehavior.Restrict);
    }
}
