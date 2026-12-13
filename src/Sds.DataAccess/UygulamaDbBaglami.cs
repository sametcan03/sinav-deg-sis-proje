using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Core.Entities;

namespace Sds.DataAccess;

public class UygulamaDbBaglami(DbContextOptions<UygulamaDbBaglami> secenekler) : DbContext(secenekler), IUygulamaDbBaglami, IDataProtectionKeyContext
{
    public DbSet<Fakulte> Fakulteler => Set<Fakulte>();
    public DbSet<Bolum> Bolumler => Set<Bolum>();
    public DbSet<Kullanici> Kullanicilar => Set<Kullanici>();
    public DbSet<AkademikDonem> AkademikDonemler => Set<AkademikDonem>();
    public DbSet<NotlandirmaKuralSeti> NotlandirmaKuralKumeleri => Set<NotlandirmaKuralSeti>();
    public DbSet<Ders> Dersler => Set<Ders>();
    public DbSet<DersOgretimElemani> DersOgretimElemanlari => Set<DersOgretimElemani>();
    public DbSet<Sinav> Sinavlar => Set<Sinav>();
    public DbSet<DenetimGunlugu> DenetimKayitlari => Set<DenetimGunlugu>();

    public DbSet<Ogrenci> Ogrenciler => Set<Ogrenci>();
    public DbSet<OptikSablon> OptikSablonlar => Set<OptikSablon>();
    public DbSet<SinavDosyasi> SinavDosyalari => Set<SinavDosyasi>();
    public DbSet<SinavDosyaIcerigi> SinavDosyaIcerikleri => Set<SinavDosyaIcerigi>();
    public DbSet<SinavSorusu> SinavSorulari => Set<SinavSorusu>();
    public DbSet<CevapAnahtari> CevapAnahtarlari => Set<CevapAnahtari>();
    public DbSet<CevapAnahtarOgesi> CevapAnahtarOgeleri => Set<CevapAnahtarOgesi>();
    public DbSet<KitapcikSoruHaritasi> KitapcikSoruHaritalari => Set<KitapcikSoruHaritasi>();
    public DbSet<OptikKayit> OptikKayitlar => Set<OptikKayit>();
    public DbSet<SinavOgrencisi> SinavOgrencileri => Set<SinavOgrencisi>();
    public DbSet<SinavSonucu> SinavSonuclari => Set<SinavSonucu>();
    public DbSet<SinavCevabi> SinavCevaplari => Set<SinavCevabi>();
    public DbSet<PuanDuzeltmesi> PuanDuzeltmeleri => Set<PuanDuzeltmesi>();
    public DbSet<OgrenmeCiktisi> OgrenmeCiktilari => Set<OgrenmeCiktisi>();
    public DbSet<SoruCiktisi> SoruCiktilari => Set<SoruCiktisi>();
    public DbSet<SinavAnalizi> SinavAnalizleri => Set<SinavAnalizi>();
    public DbSet<PuanDegisikligi> PuanDegisiklikleri => Set<PuanDegisikligi>();
    public DbSet<IyilestirmeIslemi> IyilestirmeIslemleri => Set<IyilestirmeIslemi>();
    public DbSet<SurumAnligi> SurumAnliklari => Set<SurumAnligi>();
    public DbSet<DogrulamaKodu> DogrulamaKodlari => Set<DogrulamaKodu>();

    /// <summary>Çerez ve form anahtarları: sunucu yeniden başlasa ya da birden çok örnek çalışsa da oturumlar geçerli kalır.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<OnayIstegi> OnayIstekleri => Set<OnayIstegi>();

    public override int SaveChanges(bool basariliysaTumDegisiklikleriKabulEt)
    {
        try
        {
            return base.SaveChanges(basariliysaTumDegisiklikleriKabulEt);
        }
        catch (DbUpdateException ex) when (Cevir(ex) is { } uygulamaHatasi)
        {
            throw uygulamaHatasi;
        }
    }

    public override async Task<int> SaveChangesAsync(bool basariliysaTumDegisiklikleriKabulEt,
        CancellationToken iptalBelirteci = default)
    {
        try
        {
            return await base.SaveChangesAsync(basariliysaTumDegisiklikleriKabulEt, iptalBelirteci);
        }
        catch (DbUpdateException ex) when (Cevir(ex) is { } uygulamaHatasi)
        {
            throw uygulamaHatasi;
        }
    }

    /// <summary>
    /// Veritabanı kısıt ihlallerini iş katmanının hata tiplerine çevirir.
    /// Böylece üst katmanlar PostgreSQL'e özgü hata kodlarını bilmek zorunda kalmaz.
    /// </summary>
    private static UygulamaHatasi? Cevir(DbUpdateException ex) => ex.InnerException switch
    {
        PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } =>
            new CakismaHatasi("Bu değer zaten kayıtlı."),
        PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } =>
            new CakismaHatasi("Kayıt başka kayıtlarla ilişkili olduğu için işlem yapılamadı."),
        _ => null
    };

    protected override void OnModelCreating(ModelBuilder modelOlusturucusu)
    {
        modelOlusturucusu.ApplyConfigurationsFromAssembly(typeof(UygulamaDbBaglami).Assembly);
        modelOlusturucusu.Entity<DataProtectionKey>().ToTable("data_protection_keys");

        modelOlusturucusu.Entity<Ders>().HasQueryFilter(c => !c.SilindiMi);
        modelOlusturucusu.Entity<Sinav>().HasQueryFilter(e => !e.SilindiMi && !e.Ders.SilindiMi);
        modelOlusturucusu.Entity<DersOgretimElemani>().HasQueryFilter(ci => !ci.Ders.SilindiMi);
        modelOlusturucusu.Entity<SinavSonucu>().HasQueryFilter(r => !r.Sinav.SilindiMi && !r.Sinav.Ders.SilindiMi);
        modelOlusturucusu.Entity<SinavOgrencisi>().HasQueryFilter(s => !s.Sinav.SilindiMi && !s.Sinav.Ders.SilindiMi);
        modelOlusturucusu.Entity<SinavAnalizi>().HasQueryFilter(a => !a.Sinav.SilindiMi && !a.Sinav.Ders.SilindiMi);

        // Tablo ve sütunların Türkçe adları en sonda uygulanır.
        TurkceAdlari.Uygula(modelOlusturucusu);
    }
}
