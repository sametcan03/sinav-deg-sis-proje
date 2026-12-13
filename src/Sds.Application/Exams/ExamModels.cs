using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Exams;

public record SinavSoruDto(Guid Id, int Numara, decimal EnFazlaSkorlar, string? Metin, string? Konu);

/// <summary>Listede <see cref="Questions"/> boş (null) gelir; detayda doludur.</summary>
public record SinavDto(
    Guid Id, Guid DersId, string DersKodu, string DersAdi,
    string Ad, DateOnly SinavTarihi, string Tur, string Bicim, string Durum,
    int SoruSayisi, decimal EnFazlaPuan, int KitapcikSayisi,
    bool SkorlarDagitmaDinamik, bool CokluDogruIzinVermeSecenekleri,
    Guid? OptikSablonId, string? OptikSablonAdi,
    string OlusturanAdi, DateTime OlusturmaZamani, DateTime? KilitlenmeZamani,
    DateTime? ArsivlenmeZamani, string? ArsivBasvurusu,
    bool SorularHazir, bool YonetmeYetkisi,
    List<SinavSoruDto>? Sorular, int? CokluSecimSayisi = null,
    Dictionary<string, int>? CevapAnahtarSurumleri = null, int? OptikSablonSurumu = null);

public class SinavIstegi
{
    [Required, StringLength(200)]
    public string Ad { get; init; } = string.Empty;

    [Required]
    public DateOnly SinavTarihi { get; init; }

    /// <summary>Midterm, Final, Makeup</summary>
    public SinavTuru Tur { get; init; }

    /// <summary>MultipleChoice, OpenEnded, Mixed</summary>
    public SinavBicimi Bicim { get; init; }

    /// <summary>Karma sınavda çoktan seçmeli soru sayısı: 1..k optik, k+1..n açık uçlu.</summary>
    [Range(1, 199)]
    public int? CokluSecimSayisi { get; init; }

    [Range(1, 200)]
    public int SoruSayisi { get; init; }

    [Range(typeof(decimal), "0.01", "1000")]
    public decimal EnFazlaPuan { get; init; } = 100;

    /// <summary>Kitapçık sayısı (A, B, C...). Klasik sınavda 1 olmalı.</summary>
    [Range(1, 10)]
    public int KitapcikSayisi { get; init; } = 1;

    /// <summary>true: soru puanlarını sistem eşit dağıtır. false: puanlar soru bazında girilir.</summary>
    public bool SkorlarDagitmaDinamik { get; init; } = true;

    public bool CokluDogruIzinVermeSecenekleri { get; init; }

    public Guid? OptikSablonId { get; init; }
}

public class SinavOlusturmaIstegi : SinavIstegi
{
    [Required]
    public Guid DersId { get; init; }
}

public class SinavSoruOgesi
{
    [Range(1, 200)]
    public int Numara { get; init; }

    /// <summary>Puanlar dinamik dağıtılıyorsa dikkate alınmaz.</summary>
    public decimal? EnFazlaSkorlar { get; init; }

    [StringLength(4000)]
    public string? Metin { get; init; }
}

public class SinavSorulariIstegi
{
    [Required]
    public List<SinavSoruOgesi> Sorular { get; init; } = [];
}

public class ArsivSinavIstegi
{
    /// <summary>Fiziksel/elektronik arşiv referansı (klasör no, belge no vb.).</summary>
    [Required, StringLength(500)]
    public string Basvuru { get; init; } = string.Empty;
}
