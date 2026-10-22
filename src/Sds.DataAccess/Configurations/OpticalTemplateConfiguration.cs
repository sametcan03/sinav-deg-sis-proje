using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class OpticalTemplateConfiguration : IEntityTypeConfiguration<OpticalTemplate>
{
    public void Configure(EntityTypeBuilder<OpticalTemplate> builder)
    {
        builder.ToTable("optical_templates");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.Name).IsRequired().HasMaxLength(100);
        builder.Property(t => t.BlankMarker).IsRequired().HasMaxLength(1);
        builder.Property(t => t.MultipleMarker).IsRequired().HasMaxLength(1);
        builder.Property(t => t.Encoding).HasMaxLength(50);
    }
}
