using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Sds.Application.Abstractions;
using Sds.Core.Common;
using Sds.Core.Entities;
using Sds.Core.Enums;

namespace Sds.DataAccess.Auditing;

/// <summary>Kaydedilmeden önce değişiklikleri tarar, audit_logs satırlarını aynı transaction'a ekler.</summary>
internal sealed class DenetimKayitYakalayicisi(IGuncelKullanici guncelKullanici) : SaveChangesInterceptor
{
    // Değeri loga yazılmaz, yalnızca "değişti" bilgisi kalır.
    private static readonly HashSet<string> GizliOzellikleri = ["PasswordHash"];

    // Tek başına değiştiğinde log üretmeyen alanlar (giriş sayaçları, zaman damgası).
    private static readonly HashSet<string> GurultuOzellikleri =
        ["UpdatedAt", "FailedLoginCount", "LockedUntil", "LastLoginAt"];

    // Loglanmayan türler: audit_logs'un kendisi, dosya baytları, toplu içe aktarılan satırlar.
    private static readonly HashSet<Type> AtlananTurler =
        [typeof(DenetimGunlugu), typeof(SinavDosyaIcerigi), typeof(OptikKayit), typeof(SinavCevabi)];

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData olayVerisi, InterceptionResult<int> sonuc)
    {
        if (olayVerisi.Context is { } db) DenetimKayitlariEkle(db);
        return base.SavingChanges(olayVerisi, sonuc);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData olayVerisi, InterceptionResult<int> sonuc, CancellationToken iptalBelirteci = default)
    {
        if (olayVerisi.Context is { } db) DenetimKayitlariEkle(db);
        return base.SavingChangesAsync(olayVerisi, sonuc, iptalBelirteci);
    }

    private void DenetimKayitlariEkle(DbContext db)
    {
        var simdi = DateTime.UtcNow;
        var kayitlar = new List<DenetimGunlugu>();

        foreach (var girdi in db.ChangeTracker.Entries().ToList())
        {
            if (girdi.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            if (AtlananTurler.Contains(girdi.Entity.GetType())) continue;

            if (girdi is { State: EntityState.Modified, Entity: TemelVarlik temelVarligi })
                temelVarligi.GuncellemeZamani = simdi;

            var eskiDegerler = new Dictionary<string, object?>();
            var yeniDegerler = new Dictionary<string, object?>();

            foreach (var ozellik in girdi.Properties)
            {
                var ad = ozellik.Metadata.Name;
                switch (girdi.State)
                {
                    case EntityState.Added:
                        yeniDegerler[ad] = Goster(ad, ozellik.CurrentValue);
                        break;
                    case EntityState.Deleted:
                        eskiDegerler[ad] = Goster(ad, ozellik.OriginalValue);
                        break;
                    case EntityState.Modified when ozellik.IsModified && !GurultuOzellikleri.Contains(ad):
                        if (Equals(ozellik.OriginalValue, ozellik.CurrentValue)) break;
                        eskiDegerler[ad] = Goster(ad, ozellik.OriginalValue);
                        yeniDegerler[ad] = Goster(ad, ozellik.CurrentValue);
                        break;
                }
            }

            if (girdi.State == EntityState.Modified && yeniDegerler.Count == 0) continue;

            var islem = girdi.State switch
            {
                EntityState.Added => DenetimIslemleri.Olusturma,
                EntityState.Deleted => DenetimIslemleri.ZorSilme,
                _ => YumusakSilMi(girdi) ? DenetimIslemleri.Silme : SinavDurumIslemi(girdi) ?? DenetimIslemleri.Guncelleme
            };

            var anahtarDegerleri = girdi.Metadata.FindPrimaryKey()!.Properties
                .Select(k => girdi.Property(k.Name).CurrentValue?.ToString());

            kayitlar.Add(new DenetimGunlugu
            {
                GerceklesmeZamani = simdi,
                KullaniciId = guncelKullanici.KullaniciId,
                KullaniciEpostasi = guncelKullanici.Eposta ?? "system",
                Islem = islem,
                VarlikTuru = girdi.Entity.GetType().Name,
                VarlikId = string.Join("/", anahtarDegerleri),
                EskiDegerler = eskiDegerler.Count > 0 ? JsonSerializer.Serialize(eskiDegerler) : null,
                YeniDegerler = yeniDegerler.Count > 0 ? JsonSerializer.Serialize(yeniDegerler) : null,
                IpAdresi = guncelKullanici.IpAdresi
            });
        }

        if (kayitlar.Count > 0) db.Set<DenetimGunlugu>().AddRange(kayitlar);
    }

    private static object? Goster(string ad, object? value) =>
        GizliOzellikleri.Contains(ad) ? "[gizli]" : value is Enum ? value.ToString() : value;

    /// <summary>Sınav durum geçişlerini (kilitleme, kilit açma, arşivleme) ayrı eylem olarak işaretler.</summary>
    private static string? SinavDurumIslemi(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry girdi)
    {
        if (girdi.Entity is not Sinav) return null;
        var durum = girdi.Property(nameof(Sinav.Durum));
        if (!durum.IsModified || Equals(durum.OriginalValue, durum.CurrentValue)) return null;

        return (durum.OriginalValue, durum.CurrentValue) switch
        {
            (_, SinavDurumu.Kilitli) => DenetimIslemleri.Kilitleme,
            (SinavDurumu.Kilitli, SinavDurumu.Tamamlanan) => DenetimIslemleri.KilidiAcma,
            (_, SinavDurumu.Arsivlenen) => DenetimIslemleri.Arsiv,
            _ => null
        };
    }

    private static bool YumusakSilMi(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry girdi)
    {
        if (girdi.Entity is not IYumusakSilinebilir) return false;
        var bayrak = girdi.Property(nameof(IYumusakSilinebilir.SilindiMi));
        return bayrak.IsModified && bayrak.CurrentValue is true && bayrak.OriginalValue is false;
    }
}
