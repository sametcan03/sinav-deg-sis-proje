using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class FakulteYapilandirmasi : IEntityTypeConfiguration<Fakulte>
{
    public void Configure(EntityTypeBuilder<Fakulte> olusturucu)
    {
        olusturucu.ToTable("faculties");
        olusturucu.HasKey(f => f.Id);
        olusturucu.Property(f => f.Id).ValueGeneratedNever();

        olusturucu.Property(f => f.Ad).IsRequired().HasMaxLength(200);
        olusturucu.HasIndex(f => f.Ad).IsUnique();
    }
}
