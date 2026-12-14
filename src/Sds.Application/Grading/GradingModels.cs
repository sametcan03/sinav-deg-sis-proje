using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Grading;

// ---------- Cevap anahtarı ----------

/// <param name="Cevaplar">Kitapçıktaki sıraya göre doğru seçenekler; "" = iptal edilen soru.</param>
/// <param name="SoruSirasi">Kitapçıktaki her sıranın asıl (A kitapçığı) soru numarası.</param>
/// <param name="SecenekSiralari">§9 Kitapçıktaki her sıranın şık sırası ("CABDE"; "" = asıl sırayla aynı).</param>
public record CevapAnahtarDto(string Kitapcik, List<string> Cevaplar, List<int> SoruSirasi, List<string>? SecenekSiralari = null);

public class CevapAnahtarIstegi
{
    /// <summary>
    /// Kitapçık sırasına göre doğru seçenekler (soru sayısı kadar). Örn. "A", "C";
    /// çoklu doğruya izin verilen sınavda "AC". Boş metin ("") o sorunun iptal edildiği anlamına gelir.
    /// </summary>
    [Required]
    public List<string> Cevaplar { get; init; } = [];

    /// <summary>
    /// Bu kitapçıktaki 1., 2., ... sorunun A kitapçığındaki numarası. Boş bırakılırsa sıra aynı kabul edilir.
    /// A kitapçığı için verilmez.
    /// </summary>
    public List<int>? SoruSirasi { get; init; }

    /// <summary>
    /// §9 Kitapçıktaki her sıranın şık sırası: bu kitapçığın A, B, C... şıklarının asıl sorudaki karşılıkları (örn.
    /// "CABDE"). "" = aynı sıra; null = kayıtlı sıralar korunur; [] = hepsi silinir. Yalnız şık analizi (dağılım, en çok seçilen yanlış şık) için kullanılır;
    /// puanlama kitapçığın kendi cevap anahtarıyla yapılır. A kitapçığı için verilmez.
    /// </summary>
    public List<string>? SecenekSiralari { get; init; }
}

// ---------- Optik dosya ----------

/// <param name="OnerilenSayi">Sınıf listesinde bulunamayıp benzer öğrenci önerilen satırlar (elle onaylanmalı).</param>
public record OptikIceAktarmaSonucDto(
    Guid DosyaId, string DosyaAdi, int SatirSayisi, int EslesenSayi, int YeniOgrenciSayisi,
    int YinelenenSayi, int EslesmeyenSayi, int NotlananSayi, List<string> Uyarilar, int OnerilenSayi = 0);

public record OptikKayitDto(
    Guid Id, int SatirNumarasi, string HamOgrenciNo, string HamTamAd, string? Kitapcik,
    string Cevaplar, string EslestirmeDurumu, Guid? OgrenciId, string? OgrenciNo, string? OgrenciAdi, string? Not,
    bool ElleMi = false);

/// <summary>Optikte okunmayan (ya da kağıdı okutulamayan) öğrencinin cevaplarının ekrandan girilmesi.</summary>
public class ElleCevapIstegi
{
    [Required, StringLength(20)]
    public string OgrenciNo { get; init; } = string.Empty;

    /// <summary>Öğrenci kayıtlı değilse oluşturulurken kullanılır.</summary>
    [StringLength(200)]
    public string? TamAd { get; init; }

    /// <summary>Kitapçık harfi (tek kitapçıkta boş bırakılabilir).</summary>
    [StringLength(1)]
    public string? Kitapcik { get; init; }

    /// <summary>Soru sırasıyla şıklar, ör. "ABCD-E"; "-" ya da boşluk = boş. Eksik kalan sorular boş sayılır.</summary>
    [StringLength(400)]
    public string? Cevaplar { get; init; }
}

public class OptikKayitEslestirmeIstegi
{
    /// <summary>Kaydın eşleşeceği öğrenci numarası (yoksa öğrenci oluşturulur). Ignore=true ise dikkate alınmaz.</summary>
    [StringLength(20)]
    public string? OgrenciNo { get; init; }

    /// <summary>Öğrenci adı; yeni öğrenci oluşturulursa kullanılır (boşsa optik satırdaki ad).</summary>
    [StringLength(200)]
    public string? TamAd { get; init; }

    /// <summary>true: kayıt puanlamaya alınmaz.</summary>
    public bool Yoksayma { get; init; }
}

// ---------- Sonuçlar ----------

public record NotlandirmaOzetDto(int NotlananSayi, int AtlananSayi, List<int> IptalSorular, List<string> Uyarilar);

/// <param name="Katilim">Present ya da Absent (sınıf listesinde olup sınava girmeyen).</param>
/// <param name="DuzeltmeToplami">Ek puanların (bonus, proje) toplamı.</param>
/// <param name="Harf">Düzeltilmiş puanın harf karşılığı (100'e ölçeklenir).</param>
public record SinavSonucDto(
    Guid Id, Guid OgrenciId, string OgrenciNo, string OgrenciAdi, string? Kitapcik,
    int DogruSayi, int YanlisSayi, int BosSayi, decimal? HamPuan, decimal? FinalPuani,
    string Katilim = "Katildi", decimal DuzeltmeToplami = 0, string? Harf = null);

public record SinavCevapDto(int SoruNumarasi, string? VerilenSecenek, string DogruSecenekler, bool DogruMi, bool IptalEdildiMi, decimal Puan);

public record SinavSonucAyrintiDto(SinavSonucDto Sonuc, List<SinavCevapDto> Cevaplar);

// ---------- Sınıf listesi ----------

public record SinifListesiDosyaDto(Guid Id, string DosyaAdi, long BoyutBaytlari, DateTime YuklenmeZamani);

/// <param name="OptikKayitVarMi">Bir optik satırla eşleşmiş (çoktan seçmeli).</param>
/// <param name="Katilim">Present, Absent ya da henüz sonuç yoksa null.</param>
public record SinifListesiGirdiDto(Guid OgrenciId, string OgrenciNo, string TamAd, bool OptikKayitVarMi, string? Katilim);

/// <param name="EklenenSayi">Son yüklemede listeye eklenen öğrenci sayısı.</param>
public record SinifListesiDto(List<SinifListesiDosyaDto> Dosyalar, List<SinifListesiGirdiDto> Ogrenciler, int EklenenSayi, List<string> Uyarilar);

// ---------- Ek puanlar ----------

public record PuanDuzeltmeDto(
    Guid Id, Guid SonucId, Guid OgrenciId, string OgrenciNo, string OgrenciAdi,
    string Cesit, decimal Miktar, string Gerekce, DateTime OlusturmaZamani);

public record DuzeltmeSonucDto(int EtkilenenSayi, List<string> Uyarilar);

public class BonusIstegi
{
    /// <summary>Eklenecek puan (negatif olabilir, ör. kopya cezası).</summary>
    [Range(-100, 100)]
    public decimal Miktar { get; init; }

    [StringLength(500)]
    public string? Gerekce { get; init; }

    /// <summary>Boşsa sınava giren tüm öğrencilere verilir.</summary>
    public List<Guid>? OgrenciIdler { get; init; }
}

// ---------- Açık uçlu notlar ----------

/// <param name="SoruPuanlariVarMi">Dosyada soru bazında puan (S1..Sn) vardı.</param>
public record AcikBitenIceAktarmaSonucDto(
    string DosyaAdi, int SatirSayisi, int NotlananSayi, int DevamsizSayi, int YeniOgrenciSayisi,
    bool SoruPuanlariVarMi, List<string> Uyarilar);

public class AcikBitenPuanIstegi
{
    /// <summary>Toplam not; null ise öğrenci sınava girmemiş sayılır. QuestionScores verilirse dikkate alınmaz.</summary>
    [Range(0, 1000)]
    public decimal? HamPuan { get; init; }

    /// <summary>Soru sırasına göre puanlar (isteğe bağlı).</summary>
    public List<decimal?>? SoruPuanlari { get; init; }

    /// <summary>Girilmiş notu değiştirme gerekçesi; tamamlanmış sınavda zorunlu.</summary>
    [StringLength(500)]
    public string? Gerekce { get; init; }
}
