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

/// <summary>Hesap şifresiz açılır; kişi ilk girişte e-posta koduyla şifresini kendisi belirler.</summary>
public record KullaniciOlusturmaSonucu(KullaniciDto Kullanici);

/// <summary>Kullanıcı listesinin bir sayfası; Bolumler süzgeç seçenekleridir.</summary>
public record KullaniciSayfasiDto(List<KullaniciDto> Kullanicilar, int Toplam, int Sayfa, int SayfaSayisi, List<Sds.Application.Reports.KurumSecenekDto> Bolumler);
