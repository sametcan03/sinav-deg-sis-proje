using System.ComponentModel.DataAnnotations;

namespace Sds.Application.OpticalTemplates;

public record OptikSablonDto(
    Guid Id, string Ad,
    int OgrenciNoBaslatma, int OgrenciNoBitis,
    int TamAdBaslatmasi, int TamAdBitisi,
    int KitapcikBaslatmasi, int KitapcikBitisi,
    int? SinavTurBaslatmasi, int? SinavTurBitisi,
    int CevaplarBaslatmasi, int SecenekSayisi,
    string BosIsaret, string CokluIsaret, string? Kodlama,
    bool AktifMi, int SinavSayisi);

/// <summary>Konumlar 1'den başlar, bitiş dahildir. Cevap alanı diğer tüm alanlardan sonra gelmelidir.</summary>
public class OptikSablonIstegi
{
    [Required, StringLength(100)]
    public string Ad { get; init; } = string.Empty;

    [Range(1, 1000)] public int OgrenciNoBaslatma { get; init; }
    [Range(1, 1000)] public int OgrenciNoBitis { get; init; }
    [Range(1, 1000)] public int TamAdBaslatmasi { get; init; }
    [Range(1, 1000)] public int TamAdBitisi { get; init; }
    [Range(1, 1000)] public int KitapcikBaslatmasi { get; init; }
    [Range(1, 1000)] public int KitapcikBitisi { get; init; }
    [Range(1, 1000)] public int? SinavTurBaslatmasi { get; init; }
    [Range(1, 1000)] public int? SinavTurBitisi { get; init; }
    [Range(1, 1000)] public int CevaplarBaslatmasi { get; init; }

    /// <summary>Seçenek sayısı: 5 ise A-E.</summary>
    [Range(2, 10)]
    public int SecenekSayisi { get; init; } = 5;

    /// <summary>Boşluk karakteri olabilir; form gönderiminde null'a çevrilmez.</summary>
    [Required(AllowEmptyStrings = true), StringLength(1, MinimumLength = 1)]
    [DisplayFormat(ConvertEmptyStringToNull = false)]
    public string BosIsaret { get; init; } = " ";

    [Required, StringLength(1, MinimumLength = 1)]
    public string CokluIsaret { get; init; } = "*";

    /// <summary>UTF-8, windows-1254 ya da ISO-8859-9. Boş bırakılırsa UTF-8 varsayılır.</summary>
    [StringLength(50)]
    public string? Kodlama { get; init; }

    public bool AktifMi { get; init; } = true;
}

public class OptikOnizlemeIstegi
{
    [Range(1, 200)]
    public int SoruSayisi { get; init; }

    /// <summary>Optik dosyadan örnek satırlar (en fazla 20).</summary>
    [Required, MinLength(1), MaxLength(20)]
    public List<string> Dizeler { get; init; } = [];
}

public record OptikOnizlemeSatirDto(
    int DizeNumarasi, string OgrenciNo, string TamAd, string? Kitapcik, string? SinavTuru,
    string Cevaplar, int BosSayi, int CokluSayi, int GecersizSayi, List<string> Uyarilar);
