using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Users;

public record KullaniciDto(
    Guid Id, string Eposta, string TamAd, string? KadroNumarasi, string[] Roller,
    bool AktifMi, bool SifreDegistirmesiGerekir, Guid? BolumId, string? BolumAdi,
    DateTime? SonGirisZamani, DateTime? KilitliKadar);

public class KullaniciOlusturmaIstegi
{
    [Required, EmailAddress, StringLength(254)]
    public string Eposta { get; init; } = string.Empty;

    [Required, StringLength(200)]
    public string TamAd { get; init; } = string.Empty;

    [StringLength(50)]
    public string? KadroNumarasi { get; init; }

    /// <summary>Instructor (Öğretim Elemanı), DepartmentHead (Bölüm Başkanlığı), Dean (Dekanlık Yönetimi)</summary>
    [Required, MinLength(1)]
    public string[] Roller { get; init; } = [];

    public Guid? BolumId { get; init; }
}

public class KullaniciGuncellemeIstegi
{
    /// <summary>Boş bırakılırsa e-posta değişmez.</summary>
    [EmailAddress, StringLength(254)]
    public string? Eposta { get; init; }

    [Required, StringLength(200)]
    public string TamAd { get; init; } = string.Empty;

    [StringLength(50)]
    public string? KadroNumarasi { get; init; }

    [Required, MinLength(1)]
    public string[] Roller { get; init; } = [];

    public Guid? BolumId { get; init; }
    public bool AktifMi { get; init; } = true;
}

/// <summary>Geçici şifre yalnızca bu yanıtta görünür, bir daha okunamaz.</summary>
public record KullaniciOlusturmaSonucu(KullaniciDto Kullanici, string GeciciSifre);

public record SifreSifirlamaSonucu(string GeciciSifre);

// ---------- Şifre sıfırlama talepleri ----------

public class SifreSifirlamaTeslimIstegi
{
    [Required, EmailAddress, StringLength(254)]
    public string Eposta { get; init; } = string.Empty;
}

public record SifreSifirlamaIstekDto(
    Guid Id, Guid KullaniciId, string KullaniciEpostasi, string KullaniciTamAd, string? BolumAdi,
    string Durum, DateTime OlusturmaZamani, DateTime? CozumZamani, string? CozenAdi);

/// <summary>Onaylanan talep: geçici şifre yalnızca bu yanıtta görünür.</summary>
public record SifreSifirlamaOnaySonucu(SifreSifirlamaIstekDto Istek, KullaniciDto Kullanici, string GeciciSifre);
