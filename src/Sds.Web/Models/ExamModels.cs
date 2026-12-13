using Sds.Application.Courses;
using Sds.Application.Exams;
using Sds.Application.Grading;
using Sds.Application.Mapping;
using Sds.Application.OpticalTemplates;
using Sds.Application.Outcomes;
using Sds.Application.Reports;
using Sds.Core.Enums;

namespace Sds.Web.Models;

/// <summary>Sınav sayfalarının üst kısmı (başlık, durum, işlemler, sekmeler).</summary>
public record SinavUstBilgiGorunumModeli(SinavDto Sinav, string AktifSekme);

public record SinavFormGorunumModeli(
    SinavDto? Sinav, List<OptikSablonDto> Sablonlar, List<DersDto> Dersler, SinavIstegi? Gonderilen = null, Guid? DersId = null)
{
    public string Ad => Gonderilen?.Ad ?? Sinav?.Ad ?? "";
    public DateOnly SinavTarihi => Gonderilen?.SinavTarihi ?? Sinav?.SinavTarihi ?? DateOnly.FromDateTime(DateTime.Today);
    public string Tur => Gonderilen?.Tur.ToString() ?? Sinav?.Tur ?? nameof(SinavTuru.Vize);
    public string Bicim => Gonderilen?.Bicim.ToString() ?? Sinav?.Bicim ?? nameof(SinavBicimi.CokluSecim);
    public int SoruSayisi => Gonderilen?.SoruSayisi ?? Sinav?.SoruSayisi ?? 20;
    public int? CokluSecimSayisi => Gonderilen?.CokluSecimSayisi ?? Sinav?.CokluSecimSayisi;
    public decimal EnFazlaPuan => Gonderilen?.EnFazlaPuan ?? Sinav?.EnFazlaPuan ?? 100;
    public int KitapcikSayisi => Gonderilen?.KitapcikSayisi ?? Sinav?.KitapcikSayisi ?? 1;
    public bool Dinamik => Gonderilen?.PuanlariDinamikDagit ?? Sinav?.PuanlariDinamikDagit ?? true;
    public bool CokluDogru => Gonderilen?.CokluDogruIzinVermeSecenekleri ?? Sinav?.CokluDogruIzinVermeSecenekleri ?? false;
    public Guid? SablonId => Gonderilen is not null ? Gonderilen.OptikSablonId : Sinav?.OptikSablonId;
    public Guid? SeciliDersId => (Gonderilen as SinavOlusturmaIstegi)?.DersId ?? DersId;
}

public record OgrenciAnalizSayfaGorunumModeli(SinavDto Sinav, OgrenciAnalizDto Analiz);

public record PuanTabloSayfaGorunumModeli(SinavDto Sinav, PuanTabloDto Tablo);

public record SinavGecmisGorunumModeli(SinavDto Sinav, List<Sds.Application.Common.SurumDto> AnahtarSurumleri, List<PuanDegisiklikDto> Degisiklikler);

public record SinavAyrintiGorunumModeli(SinavDto Sinav, SinavFormGorunumModeli Form);

public class CevapAnahtarFormu
{
    public List<string?> Cevaplar { get; set; } = [];

    /// <summary>Virgülle ayrılmış asıl soru numaraları (ör. "5,4,3,2,1").</summary>
    public string? SoruSirasi { get; set; }
}

/// <param name="Kayitlar">Optik dosyanın satırları: cevap anahtarı bunlardan birinden seçilebilir.</param>
public record CevapAnahtarSayfaGorunumModeli(
    SinavDto Sinav, List<string> Kitapciklar, Dictionary<string, CevapAnahtarDto> Anahtarlar, int SecenekSayisi, List<OptikKayitDto> Kayitlar,
    CevapAnahtarTaslakDto? Taslak = null, bool AiYapilandirilmis = false);

public record OptikSayfaGorunumModeli(
    SinavDto Sinav, List<OptikKayitDto> Kayitlar, EslestirmeDurumu? Filtre, OptikIceAktarmaSonucDto? SonIceAktarma);

public record SonuclarSayfaGorunumModeli(SinavDto Sinav, List<SinavSonucDto> Sonuclar, PuanOzetDto Ozet);

public record SonucAyrintiGorunumModeli(SinavDto Sinav, SinavSonucAyrintiDto Ayrinti, List<Sds.Application.Reports.OgrenciCiktiDto>? Ciktilar = null);

public record EslestirmeSayfaGorunumModeli(SinavDto Sinav, SinavEslestirmeDto Eslestirme, SinavKagitDto? Kagit, List<OgrenmeCiktiDto> Ciktilar);

public record RaporSayfaGorunumModeli(SinavDto Sinav, SinavRaporDto Rapor, bool AiYapilandirilmis,
    List<Sds.Application.Improvements.IyilestirmeDto>? Iyilestirmeler = null,
    Dictionary<int, List<SoruKullanimDto>>? Gecmis = null);

/// <summary>Optikte okunmayan öğrenci için cevap girişi kutusu (sihirbaz 3. adım ve Optik sayfası).</summary>
/// <param name="Controller">Formun gönderileceği denetleyici ("Sihirbaz" ya da "Sinavlar").</param>
/// <param name="Ogrenciler">Seçilebilecek öğrenciler (sınıf listesinde optik kaydı olmayanlar); boşsa numara yazılır.</param>
public record ElleCevaplarGorunumModeli(SinavDto Sinav, string Controller, List<(string No, string Ad)> Ogrenciler, int SecenekSayisi,
    List<OptikKayitDto> Girilen);
