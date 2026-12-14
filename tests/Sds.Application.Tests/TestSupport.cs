using Microsoft.EntityFrameworkCore;
using Sds.Application.Abstractions;
using Sds.Application.Common;
using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Core.Entities;
using Sds.Core.Enums;
using Sds.DataAccess;

namespace Sds.Application.Tests;

public class SahteGuncelKullanici : IGuncelKullanici
{
    public Guid? KullaniciId { get; set; } = Guid.NewGuid();
    public string? Eposta => "test@test.local";
    public string? TamAd => "Test";
    public KullaniciRolleri Roller { get; set; } = KullaniciRolleri.Dekan;
    public bool SifreDegistirmesiGerekir => false;
    public string? IpAdresi => null;
    public bool TumFakultelerMi { get; set; }
    public Guid? SeciliFakulteId { get; set; }
}

public static class TestDb
{
    /// <summary>Her çağrıda boş, bellek içi bir veritabanı.</summary>
    public static UygulamaDbBaglami Olustur() => new(new DbContextOptionsBuilder<UygulamaDbBaglami>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);
}

/// <summary>
/// İki fakülteli örnek kurum: Teknoloji (Bilgisayar, Elektrik) ve Mühendislik (Makine). Her birinde Dekanlık,
/// bölüm başkanları ve öğretim elemanları vardır. <see cref="As"/> isteği yapan kullanıcıyı değiştirir;
/// servisler her çağrıda yeni kapsamla oluşturulur.
/// </summary>
public class TestKurumu
{
    public UygulamaDbBaglami Db { get; } = TestDb.Olustur();
    public SahteGuncelKullanici Guncel { get; } = new();

    public Fakulte Teknik { get; } = new() { Ad = "Teknoloji" };
    public Fakulte Eng { get; } = new() { Ad = "Mühendislik" };
    public Bolum Cs { get; }
    public Bolum Ee { get; }
    public Bolum Ben { get; }

    public Kullanici TeknikDekani { get; }
    public Kullanici CsBaskani { get; }
    public Kullanici EeBaskani { get; }
    public Kullanici CsOgretmeni { get; }
    public Kullanici CsOgretmen2 { get; }
    public Kullanici EeOgretmeni { get; }
    public Kullanici EngDekani { get; }
    public Kullanici BenOgretmeni { get; }

    public AkademikDonem TeknikDonemi { get; }
    public AkademikDonem EngDonemi { get; }
    public NotlandirmaKuralSeti TeknikKurallari { get; }
    public NotlandirmaKuralSeti EngKurallari { get; }

    public TestKurumu()
    {
        Cs = new Bolum { Ad = "Bilgisayar", FakulteId = Teknik.Id, Fakulte = Teknik };
        Ee = new Bolum { Ad = "Elektrik", FakulteId = Teknik.Id, Fakulte = Teknik };
        Ben = new Bolum { Ad = "Makine", FakulteId = Eng.Id, Fakulte = Eng };
        TeknikDekani = Kisi("dekan", KullaniciRolleri.Dekan | KullaniciRolleri.OgretimElemani, Cs);
        CsBaskani = Kisi("bb.bil", KullaniciRolleri.BolumBaskani | KullaniciRolleri.OgretimElemani, Cs);
        EeBaskani = Kisi("bb.elk", KullaniciRolleri.BolumBaskani | KullaniciRolleri.OgretimElemani, Ee);
        CsOgretmeni = Kisi("hoca.bil", KullaniciRolleri.OgretimElemani, Cs);
        CsOgretmen2 = Kisi("hoca2.bil", KullaniciRolleri.OgretimElemani, Cs);
        EeOgretmeni = Kisi("hoca.elk", KullaniciRolleri.OgretimElemani, Ee);
        EngDekani = Kisi("dekan.muh", KullaniciRolleri.Dekan, Ben);
        BenOgretmeni = Kisi("hoca.mak", KullaniciRolleri.OgretimElemani, Ben);
        TeknikKurallari = Kurallar1(Teknik);
        EngKurallari = Kurallar1(Eng);
        TeknikDonemi = new AkademikDonem { FakulteId = Teknik.Id, Yil = "2026-2027", Sezon = Donem.Guz, NotlandirmaKuralSetId = TeknikKurallari.Id };
        EngDonemi = new AkademikDonem { FakulteId = Eng.Id, Yil = "2026-2027", Sezon = Donem.Guz, NotlandirmaKuralSetId = EngKurallari.Id };

        Db.AddRange(Teknik, Eng, Cs, Ee, Ben, TeknikDekani, CsBaskani, EeBaskani, CsOgretmeni, CsOgretmen2, EeOgretmeni, EngDekani, BenOgretmeni,
            TeknikKurallari, EngKurallari, TeknikDonemi, EngDonemi);
        Db.SaveChanges();
        Olarak(TeknikDekani);
    }

    /// <summary>Fakültenin varsayılan kurallarla 1. sürümü.</summary>
    private static NotlandirmaKuralSeti Kurallar1(Fakulte fakulte)
    {
        var set = new NotlandirmaKuralSeti { FakulteId = fakulte.Id, Surum = 1, Not = "İlk sürüm" };
        new Application.Grading.NotlandirmaPolitikasi().Yaz(set);
        return set;
    }

    private static Kullanici Kisi(string ad, KullaniciRolleri roller, Bolum bolum) => new()
    {
        Eposta = $"{ad}@test.local", TamAd = ad, Roller = roller,
        BolumId = bolum.Id, Bolum = bolum, SifreKarmasi = "x"
    };

    public TestKurumu Olarak(Kullanici kullanici)
    {
        Guncel.KullaniciId = kullanici.Id;
        Guncel.Roller = kullanici.Roller;
        return this;
    }

    public KurumKapsami Kurum => new(Db, Guncel);
    public DersKapsami Kapsam => new(Db, Guncel, Kurum);
    public Application.Grading.NotKurallariServisi Kurallar => new(Db, Guncel, Kurum, new Application.Grading.NotlandirmaPolitikasi());
    public DersServisi Dersler => new(Db, Guncel, Kapsam, Kurum, Kurallar);
    public SinavErisimi Erisim => new(Db, Kapsam, Kurum);

    /// <summary>Doğrudan veritabanına ders (ve isteğe bağlı sınav) ekler.</summary>
    public Ders Ders(Bolum bolum, AkademikDonem? donem = null, params Kullanici[] ogretimElemanlari)
    {
        var ders = new Ders
        {
            Kod = "D" + Guid.NewGuid().ToString("N")[..6], Ad = "Ders",
            BolumId = bolum.Id, AkademikDonemId = (donem ?? (bolum.FakulteId == Teknik.Id ? TeknikDonemi : EngDonemi)).Id
        };
        Db.Dersler.Add(ders);
        foreach (var i in ogretimElemanlari)
            Db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = ders.Id, KullaniciId = i.Id });
        Db.SaveChanges();
        return ders;
    }

    /// <summary>Derse yardımcı öğretim elemanı ekler (doğrudan veritabanına).</summary>
    public void Yardimci(Ders ders, Kullanici kullanici)
    {
        Db.DersOgretimElemanlari.Add(new DersOgretimElemani { DersId = ders.Id, KullaniciId = kullanici.Id, Rol = DersRolu.Yardimci });
        Db.SaveChanges();
    }

    public Sinav Sinav(Ders ders)
    {
        var sinav = new Sinav { DersId = ders.Id, Ad = "Vize" };
        Db.Sinavlar.Add(sinav);
        Db.SaveChanges();
        return sinav;
    }
}
