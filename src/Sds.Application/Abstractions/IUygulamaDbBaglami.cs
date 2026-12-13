using Microsoft.EntityFrameworkCore;
using Sds.Core.Entities;

namespace Sds.Application.Abstractions;

public interface IUygulamaDbBaglami
{
    DbSet<Fakulte> Fakulteler { get; }
    DbSet<Bolum> Bolumler { get; }
    DbSet<Kullanici> Kullanicilar { get; }
    DbSet<SifreSifirlamaIstegi> SifreSifirlamaIstekleri { get; }
    DbSet<AkademikDonem> AkademikDonemler { get; }
    DbSet<NotlandirmaKuralSeti> NotlandirmaKuralKumeleri { get; }
    DbSet<Ders> Dersler { get; }
    DbSet<DersOgretimElemani> DersOgretimElemanlari { get; }
    DbSet<Sinav> Sinavlar { get; }
    DbSet<SinavSorusu> SinavSorulari { get; }
    DbSet<OptikSablon> OptikSablonlar { get; }
    DbSet<CevapAnahtari> CevapAnahtarlari { get; }
    DbSet<CevapAnahtarOgesi> CevapAnahtarOgeleri { get; }
    DbSet<KitapcikSoruHaritasi> KitapcikSoruHaritalari { get; }
    DbSet<SinavDosyasi> SinavDosyalari { get; }
    DbSet<SinavDosyaIcerigi> SinavDosyaIcerikleri { get; }
    DbSet<OptikKayit> OptikKayitlar { get; }
    DbSet<Ogrenci> Ogrenciler { get; }
    DbSet<SinavOgrencisi> SinavOgrencileri { get; }
    DbSet<SinavSonucu> SinavSonuclari { get; }
    DbSet<SinavCevabi> SinavCevaplari { get; }
    DbSet<PuanDuzeltmesi> PuanDuzeltmeleri { get; }
    DbSet<PuanDegisikligi> PuanDegisiklikleri { get; }
    DbSet<IyilestirmeIslemi> IyilestirmeIslemleri { get; }
    DbSet<SurumAnligi> SurumAnliklari { get; }
    DbSet<OgrenmeCiktisi> OgrenmeCiktilari { get; }
    DbSet<SoruCiktisi> SoruCiktilari { get; }
    DbSet<SinavAnalizi> SinavAnalizleri { get; }
    DbSet<DenetimGunlugu> DenetimKayitlari { get; }
    DbSet<DersOgrenciBasarisizligi> DersOgrenciBasarisizliklari { get; }
    DbSet<SifreSifirlamaKodu> SifreSifirlamaKodlari { get; }
    DbSet<OnayIstegi> OnayIstekleri { get; }

    Task<int> SaveChangesAsync(CancellationToken iptalBelirteci = default);
}
