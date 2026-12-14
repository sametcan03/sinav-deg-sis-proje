using System.ComponentModel.DataAnnotations;
using Sds.Core.Enums;

namespace Sds.Application.Courses;

/// <param name="Rol">Responsible (sorumlu) ya da Assistant (yardımcı).</param>
public record DersOgretimElemaniDto(Guid KullaniciId, string TamAd, string Rol = "Sorumlu");

/// <summary>Derse atanabilecek öğretim elemanı (dersin fakültesinden, aktif).</summary>
public record OgretimElemaniAdayDto(Guid Id, string TamAd, string? BolumAdi);

/// <param name="VizeAgirligi">Dönem notunda vizenin yüzde ağırlığı (kalanı final/bütünleme).</param>
/// <param name="Donem">Fall, Spring, Summer</param>
/// <param name="DonemDurumu">Dersin döneminin durumu: Open, Closed, Archived. Yalnızca açık dönemde değişiklik yapılır.</param>
public record DersDto(
    Guid Id, string Kod, string Ad, string AkademikYil, string Donem,
    Guid BolumId, string BolumAdi, string FakulteAdi,
    List<DersOgretimElemaniDto> OgretimElemanlari, int VizeAgirligi = 40,
    Guid AkademikDonemId = default, string DonemDurumu = "Acik",
    int? Yariyil = null, decimal? Kredi = null, decimal? Akts = null,
    List<Sds.Application.Reports.PlanOgeDto>? Plan = null, bool BaskanGorebilir = false,
    string RaporDurumu = "Taslak", DateTime? RaporGonderimZamani = null, string? RevizyonNotu = null);

/// <summary>Bölüm Başkanlığının revizyon isteği: neyin düzeltilmesi gerektiği.</summary>
public class RevizyonIstegi
{
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Revizyon gerekçesi zorunludur.")]
    [System.ComponentModel.DataAnnotations.StringLength(2000)]
    public string Not { get; init; } = string.Empty;
}

public class DersIstegi
{
    [Required, StringLength(30)]
    public string Kod { get; init; } = string.Empty;

    [Required, StringLength(200)]
    public string Ad { get; init; } = string.Empty;

    [Range(1, 12)]
    public int? Yariyil { get; init; }

    [Range(0, 50)]
    public decimal? Kredi { get; init; }

    [Range(0, 60)]
    public decimal? Akts { get; init; }

    /// <summary>Dersin açıldığı akademik dönem; açık olmalı.</summary>
    [Required]
    public Guid AkademikDonemId { get; init; }

    [Required]
    public Guid BolumId { get; init; }

    /// <summary>Dönem notunda vizenin yüzde ağırlığı; kalanı final (ya da bütünleme). Boşsa dönemin not kurallarındaki varsayılan.</summary>
    [Range(0, 100)]
    public int? VizeAgirligi { get; init; }
}

public class OgretimElemaniAtamaIstegi
{
    [Required]
    public Guid KullaniciId { get; init; }

    /// <summary>Responsible (varsayılan) ya da Assistant.</summary>
    public DersRolu Rol { get; init; } = DersRolu.Sorumlu;
}

/// <summary>Değerlendirme planı: bileşen türü (Midterm, Quiz, Homework, Practice, Project, Final) ve yüzde ağırlık; toplam 100.</summary>
public class DegerlendirmePlanIstegi
{
    [Required, MinLength(1)]
    public List<Sds.Application.Reports.PlanOgeDto> Bilesenler { get; init; } = [];

    /// <summary>
    /// §7 Gruplu plan: yarıyıl içi grubunun dönem notundaki ağırlığı (1-100). Verilirse <see cref="Bilesenler"/>'deki
    /// ağırlıklar finalden başka bileşenlerin grup içi paylarıdır (toplam 100); final kalan payı alır.
    /// </summary>
    [Range(1, 100)]
    public int? YariyilIciAgirligi { get; init; }
}

public class DersAgirlikIstegi
{
    /// <summary>Vizenin yüzde ağırlığı (0-100); final/bütünleme kalan yüzdedir.</summary>
    [Range(0, 100)]
    public int VizeAgirligi { get; init; } = 40;
}
