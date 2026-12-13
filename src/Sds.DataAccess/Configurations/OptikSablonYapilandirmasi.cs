using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class OptikSablonYapilandirmasi : IEntityTypeConfiguration<OptikSablon>
{
    public void Configure(EntityTypeBuilder<OptikSablon> olusturucu)
    {
        olusturucu.ToTable("optical_templates");
        olusturucu.HasKey(t => t.Id);
        olusturucu.Property(t => t.Id).ValueGeneratedNever();

        olusturucu.Property(t => t.Ad).IsRequired().HasMaxLength(100);
        olusturucu.Property(t => t.BosIsaret).IsRequired().HasMaxLength(1);
        olusturucu.Property(t => t.CokluIsaret).IsRequired().HasMaxLength(1);
        olusturucu.Property(t => t.Kodlama).HasMaxLength(50);
    }
}
