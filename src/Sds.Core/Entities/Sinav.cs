using Sds.Core.Common;
using Sds.Core.Enums;

namespace Sds.Core.Entities;

public class Sinav : TemelVarlik, IYumusakSilinebilir
{
    public Guid DersId { get; set; }
    public Ders Ders { get; set; } = null!;

    public string Ad { get; set; } = string.Empty;
    public DateOnly SinavTarihi { get; set; }

    public SinavTuru Tur { get; set; }
    public SinavBicimi Bicim { get; set; }
    public SinavDurumu Durum { get; set; } = SinavDurumu.Taslak;

    public int SoruSayisi { get; set; }

    /// <summary>Karma sınavda çoktan seçmeli soru sayısı (1..QuestionCount-1); 1..k çoktan seçmeli, k+1..n açık uçlu.</summary>
    public int? CokluSecimSayisi { get; set; }
    public decimal EnFazlaPuan { get; set; } = 100;
    public int KitapcikSayisi { get; set; } = 1;
    public bool PuanlariDinamikDagit { get; set; } = true;
    public bool CokluDogruIzinVermeSecenekleri { get; set; }

    public Guid? OptikSablonId { get; set; }

    /// <summary>3.5 Son puanlamada kullanılan cevap anahtarı sürümleri (jsonb): {"A":2,"B":1}.</summary>
    public string? CevapAnahtarSurumleri { get; set; }

    /// <summary>3.5 Optik verinin okunduğu şablon sürümü.</summary>
    public int? OptikSablonSurumu { get; set; }
    public OptikSablon? OptikSablon { get; set; }

    public Guid OlusturanKullaniciId { get; set; }
    public Kullanici OlusturanKullanici { get; set; } = null!;

    public DateTime? KilitlenmeZamani { get; set; }
    public Guid? KilitleyenKullaniciId { get; set; }

    /// <summary>§10 Sınavın genel değerlendirmesi: öğretim elemanının yazdığı ya da yapay zekâ yorumundan düzenlediği metin.</summary>
    public string? GenelDegerlendirme { get; set; }
    public DateTime? GenelDegerlendirmeZamani { get; set; }

    public DateTime? ArsivlenmeZamani { get; set; }
    public string? ArsivBasvurusu { get; set; }

    public bool SilindiMi { get; set; }
    public DateTime? SilinmeZamani { get; set; }
    public Guid? SilenKullaniciId { get; set; }

    public ICollection<SinavDosyasi> Dosyalar { get; set; } = new List<SinavDosyasi>();
    public ICollection<SinavSorusu> Sorular { get; set; } = new List<SinavSorusu>();
    public ICollection<CevapAnahtari> CevapAnahtarlari { get; set; } = new List<CevapAnahtari>();
    public ICollection<SinavSonucu> Sonuclar { get; set; } = new List<SinavSonucu>();
    public ICollection<SinavOgrencisi> Ogrenciler { get; set; } = new List<SinavOgrencisi>();
}
