using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Mapping;

public record SinavKagitDto(
    Guid DosyaId, string DosyaAdi, string IcerikTuru, long BoyutBaytlari, DateTime YuklenmeZamani,
    int MetinUzunlugu, string MetinOnizlemesi, int AyristirilanSoruSayisi = 0);

public class SinavKagitMetinIstegi
{
    /// <summary>Sınav kağıdının düz metni (sorular).</summary>
    [Required, StringLength(500_000, MinimumLength = 10)]
    public string Metin { get; init; } = string.Empty;
}

public record CiktiBaglantiDto(
    Guid CiktiId, int CiktiNumarasi, string Kod, string Aciklama,
    string Durum, string Kaynak, decimal? Guven, string? Dayanak, string? AiModeli,
    bool BirincilMi = false, decimal Pay = 100);

public record SoruEslestirmeDto(int Numara, string? Metin, string? Konu, decimal EnFazlaSkorlar, List<CiktiBaglantiDto> Ciktilar);

public record SinavEslestirmeDto(
    Guid SinavId, bool KagitVarMi, string? KagitDosyaAdi, bool AiYapilandirilmis,
    int OnerilenSayi, int OnayliSayi, int EslesmemisSoruSayisi,
    List<SoruEslestirmeDto> Sorular);

public class EslestirmeOnermeIstegi
{
    /// <summary>true: soruların mevcut metin ve konuları da yapay zekanın önerisiyle değiştirilir.</summary>
    public bool UzerineYazmaKonulari { get; init; }

    /// <summary>4.3 Taranmış (metni çıkarılamayan) PDF'in kişisel veri içermediğini öğretim elemanı onaylar.</summary>
    public bool TaranmisOnaylamaBelgesi { get; init; }
}

public class SoruCiktilariIstegi
{
    /// <summary>Sorunun bağlı olduğu kazanımlar (onaylı). Listede olmayan yapay zeka önerileri reddedilir.</summary>
    [Required]
    public List<Guid> CiktiIdler { get; init; } = [];

    /// <summary>Birincil çıktı (OutcomeIds içinden). Birden çok çıktıda verilmezse ilk sıradaki birincil olur.</summary>
    public Guid? BirincilCiktiId { get; init; }

    /// <summary>Puan payları (%, çıktı → pay); toplam 100. Verilmezse eşit bölünür.</summary>
    public Dictionary<Guid, decimal>? Agirliklar { get; init; }

    /// <summary>Doluysa sorunun konusu güncellenir; "" konuyu siler.</summary>
    [StringLength(200)]
    public string? Konu { get; init; }
}
