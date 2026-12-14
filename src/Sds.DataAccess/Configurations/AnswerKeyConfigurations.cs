using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class CevapAnahtarYapilandirmasi : IEntityTypeConfiguration<CevapAnahtari>
{
    public void Configure(EntityTypeBuilder<CevapAnahtari> olusturucu)
    {
        olusturucu.ToTable("answer_keys");
        olusturucu.HasKey(k => k.Id);
        olusturucu.Property(k => k.Id).ValueGeneratedNever();

        olusturucu.Property(k => k.Kitapcik).IsRequired().HasMaxLength(5);
        olusturucu.HasIndex(k => new { k.SinavId, k.Kitapcik }).IsUnique();

        olusturucu.HasOne(k => k.Sinav)
            .WithMany(e => e.CevapAnahtarlari)
            .HasForeignKey(k => k.SinavId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class CevapAnahtarOgeYapilandirmasi : IEntityTypeConfiguration<CevapAnahtarOgesi>
{
    public void Configure(EntityTypeBuilder<CevapAnahtarOgesi> olusturucu)
    {
        olusturucu.ToTable("answer_key_items");
        olusturucu.HasKey(i => new { i.CevapAnahtarId, i.Konum });

        olusturucu.Property(i => i.DogruSecenekler).IsRequired().HasMaxLength(10);

        olusturucu.HasOne(i => i.CevapAnahtari)
            .WithMany(k => k.Ogeler)
            .HasForeignKey(i => i.CevapAnahtarId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class KitapcikSoruHaritaYapilandirmasi : IEntityTypeConfiguration<KitapcikSoruHaritasi>
{
    public void Configure(EntityTypeBuilder<KitapcikSoruHaritasi> olusturucu)
    {
        olusturucu.ToTable("booklet_question_maps");
        olusturucu.HasKey(m => new { m.SinavId, m.Kitapcik, m.Konum });
        olusturucu.Property(m => m.SecenekSirasi).HasMaxLength(10);

        olusturucu.Property(m => m.Kitapcik).IsRequired().HasMaxLength(5);

        olusturucu.HasOne<Sinav>()
            .WithMany()
            .HasForeignKey(m => m.SinavId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
