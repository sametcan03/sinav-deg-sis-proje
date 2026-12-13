using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class OgrenciYapilandirmasi : IEntityTypeConfiguration<Ogrenci>
{
    public void Configure(EntityTypeBuilder<Ogrenci> olusturucu)
    {
        olusturucu.ToTable("students");
        olusturucu.HasKey(s => s.Id);
        olusturucu.Property(s => s.Id).ValueGeneratedNever();

        olusturucu.Property(s => s.OgrenciNo).IsRequired().HasMaxLength(20);
        olusturucu.HasIndex(s => s.OgrenciNo).IsUnique();
        olusturucu.Property(s => s.TamAd).IsRequired().HasMaxLength(200);
    }
}
