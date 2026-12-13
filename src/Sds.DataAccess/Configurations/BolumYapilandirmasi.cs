using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class BolumYapilandirmasi : IEntityTypeConfiguration<Bolum>
{
    public void Configure(EntityTypeBuilder<Bolum> olusturucu)
    {
        olusturucu.ToTable("departments");
        olusturucu.HasKey(d => d.Id);
        olusturucu.Property(d => d.Id).ValueGeneratedNever();

        olusturucu.Property(d => d.Ad).IsRequired().HasMaxLength(200);
        olusturucu.HasIndex(d => new { d.FakulteId, d.Ad }).IsUnique();

        olusturucu.HasOne(d => d.Fakulte)
            .WithMany(f => f.Bolumler)
            .HasForeignKey(d => d.FakulteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
