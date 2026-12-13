using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sds.Core.Entities;

namespace Sds.DataAccess.Configurations;

public class NotlandirmaKuralSetYapilandirmasi : IEntityTypeConfiguration<NotlandirmaKuralSeti>
{
    public void Configure(EntityTypeBuilder<NotlandirmaKuralSeti> olusturucu)
    {
        olusturucu.ToTable("grading_rule_sets", t =>
        {
            t.HasCheckConstraint("ck_not_kurallari_esikler", "oc_yetersiz_esigi < oc_yeterli_esigi");
            t.HasCheckConstraint("ck_not_kurallari_vize_agirligi", "varsayilan_vize_agirligi BETWEEN 0 AND 100");
        });
        olusturucu.HasKey(r => r.Id);
        olusturucu.Property(r => r.Id).ValueGeneratedNever();

        olusturucu.Property(r => r.Not).IsRequired().HasMaxLength(500);
        olusturucu.Property(r => r.HarfNotlari).IsRequired().HasColumnType("jsonb");
        olusturucu.Property(r => r.VarsayilanDegerlendirmePlani).HasColumnType("jsonb");
        olusturucu.Property(r => r.GecenHarf).IsRequired().HasMaxLength(4);
        olusturucu.Property(r => r.GecenPuan).HasPrecision(5, 2);
        olusturucu.Property(r => r.EnAzFinalPuani).HasPrecision(5, 2);
        olusturucu.Property(r => r.CiktiZayifEsik).HasPrecision(5, 2);
        olusturucu.Property(r => r.CiktiIyiEsik).HasPrecision(5, 2);

        olusturucu.HasIndex(r => new { r.FakulteId, r.Surum }).IsUnique();

        olusturucu.HasOne(r => r.Fakulte)
            .WithMany()
            .HasForeignKey(r => r.FakulteId)
            .OnDelete(DeleteBehavior.Restrict);

        olusturucu.HasOne<Kullanici>()
            .WithMany()
            .HasForeignKey(r => r.OlusturanKullaniciId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
