using System.ComponentModel.DataAnnotations;

namespace Sds.Application.Grading;

/// <param name="Donemler">Bu sürüme bağlı dönemler ("2026-2027 Güz (Açık)").</param>
public record NotlandirmaKuralSetDto(
    Guid Id, int Surum, string Not, DateTime OlusturmaZamani, string? Olusturan, string? GecerlilikBaslangici,
    List<HarfNotAraligi> HarfNotlari, string GecenHarf, decimal GecenPuan, decimal EnAzFinalPuani,
    int VarsayilanVizeAgirligi, decimal CiktiZayifEsik, decimal CiktiIyiEsik, List<string> Donemler,
    List<Reports.PlanOgeDto>? VarsayilanPlan = null, DateOnly? GecerliTarih = null);

/// <summary>Yeni not kuralları sürümü. Yürürlük dönemi ve sonraki açık dönemlere uygulanır.</summary>
public class NotKurallariIstegi
{
    /// <summary>Harf aralıkları; en az birinin alt sınırı 0 olmalı.</summary>
    [Required, MinLength(2)]
    public List<HarfNotAraligi> HarfNotlari { get; init; } = [];

    [Required, StringLength(4)]
    public string GecenHarf { get; init; } = "DD";

    [Range(0, 100)]
    public decimal GecenPuan { get; init; } = 50;

    [Range(0, 100)]
    public decimal EnAzFinalPuani { get; init; } = 50;

    [Range(0, 100)]
    public int VarsayilanVizeAgirligi { get; init; } = 40;

    /// <summary>Yeni derslerin varsayılan değerlendirme planı (bileşen, adet, ağırlık; toplam 100). Verilmezse vize + final.</summary>
    public List<Reports.PlanOgeDto>? VarsayilanPlan { get; init; }

    [Range(0, 100)]
    public decimal CiktiZayifEsik { get; init; } = 50;

    [Range(0, 100)]
    public decimal CiktiIyiEsik { get; init; } = 70;

    /// <summary>Yürürlük dönemi: fakültenin açık dönemlerinden biri. Bu ve sonraki açık dönemler yeni sürümü kullanır.</summary>
    [Required]
    public Guid KaynakDonemId { get; init; }

    /// <summary>Yürürlük tarihi; verilmezse yayım günü.</summary>
    public DateOnly? GecerliTarih { get; init; }

    /// <summary>Değişikliğin gerekçesi (denetim için).</summary>
    [Required, StringLength(500, MinimumLength = 3)]
    public string Not { get; init; } = string.Empty;
}
