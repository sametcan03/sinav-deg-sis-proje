using System.ComponentModel.DataAnnotations;

namespace Sds.Web.Models;

public class GirisGorunumModeli
{
    [Required(ErrorMessage = "E-posta gerekli."), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin."), Display(Name = "E-posta")]
    public string Eposta { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre gerekli."), DataType(DataType.Password), Display(Name = "Şifre")]
    public string Sifre { get; set; } = string.Empty;

    public string? DonusUrl { get; set; }
}

public class SifreDegistirmeGorunumModeli
{
    [Required(ErrorMessage = "Mevcut şifre gerekli."), DataType(DataType.Password), Display(Name = "Mevcut şifre")]
    public string GuncelSifre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifre gerekli."), DataType(DataType.Password), Display(Name = "Yeni şifre")]
    public string YeniSifre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre tekrarı gerekli."), DataType(DataType.Password), Display(Name = "Yeni şifre (tekrar)")]
    [Compare(nameof(YeniSifre), ErrorMessage = "Şifreler eşleşmiyor.")]
    public string OnaylamaSifresi { get; set; } = string.Empty;
}

/// <summary>1. adım: kurum e-postası.</summary>
public class KodIsteGorunumModeli
{
    [Required(ErrorMessage = "E-posta gerekli."), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin."), StringLength(254), Display(Name = "Kurum e-postası")]
    public string Eposta { get; set; } = string.Empty;
}

/// <summary>2. adım: e-postaya gelen 6 haneli kod.</summary>
public class KodDogrulamaGorunumModeli
{
    [Required(ErrorMessage = "E-posta gerekli."), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin."), StringLength(254), Display(Name = "Kurum e-postası")]
    public string Eposta { get; set; } = string.Empty;

    [Required(ErrorMessage = "Kod gerekli."), RegularExpression("^[0-9]{6}$", ErrorMessage = "Kod 6 haneli bir sayı olmalı."), Display(Name = "Doğrulama kodu")]
    public string Kod { get; set; } = string.Empty;
}

/// <summary>3. adım: yeni şifre (kod doğrulandıktan sonra).</summary>
public class SifreBelirlemeGorunumModeli
{
    [Required(ErrorMessage = "Yeni şifre gerekli."), StringLength(128), DataType(DataType.Password), Display(Name = "Yeni şifre")]
    public string YeniSifre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre tekrarı gerekli."), StringLength(128), DataType(DataType.Password), Display(Name = "Yeni şifre (tekrar)")]
    [Compare(nameof(YeniSifre), ErrorMessage = "Şifreler eşleşmiyor.")]
    public string OnaylamaSifresi { get; set; } = string.Empty;

    public string Eposta { get; set; } = string.Empty;
    public bool IlkGiris { get; set; }
}
