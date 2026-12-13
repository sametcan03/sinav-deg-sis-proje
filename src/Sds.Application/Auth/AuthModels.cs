using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Auth;

public class GirisIstegi
{
    [Required, StringLength(254)]
    public string Eposta { get; init; } = string.Empty;

    [Required, StringLength(128)]
    public string Sifre { get; init; } = string.Empty;
}

public class SifreDegistirmeIstegi
{
    [Required, StringLength(128)]
    public string GuncelSifre { get; init; } = string.Empty;

    [Required, StringLength(128)]
    public string YeniSifre { get; init; } = string.Empty;
}

public record KullaniciBilgisi(Guid Id, string Eposta, string TamAd, string[] Roller);

public record GirisYaniti(string ErisimBelirteci, DateTime BitisZamani, bool SifreDegistirmesiGerekir, KullaniciBilgisi Kullanici)
{
    /// <summary>Web oturum çerezine yazılır; API yanıtında gösterilmez.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? GuvenlikDamgasi { get; init; }
}

/// <param name="BolumId">Kullanıcının bölümü; Dekanlık ve Bölüm Başkanlığı kapsamı buradan gelir.</param>
public record BenYaniti(Guid Id, string? Eposta, string? Ad, string[] Roller, bool SifreDegistirmesiGerekir,
    Guid? BolumId = null, Guid? FakulteId = null);

public enum GirisDurumu { Basari, GecersizKimlikBilgileri, HesapKilitli }

public record GirisCiktisi(GirisDurumu Durum, GirisYaniti? Yanit = null);

public enum SifreDegistirmeDurumu { Basari, YanlisGuncelSifre, PolitikaIhlali, KullaniciBulunamadi }

public record SifreDegistirmeSonucu(SifreDegistirmeDurumu Durum, string? Mesaj = null);
