using Sds.Core.Common;

namespace Sds.Core.Entities;

/// <summary>
/// Bir fakültenin not kurallarının bir sürümü (yönerge §2, §6). Dekanlık yeni sürüm yayımlar; sürüm, yürürlük dönemi
/// ve sonrasındaki açık dönemlere uygulanır. Kapalı ve arşivdeki dönemler bağlı oldukları sürümde kalır, böylece
/// kesinleşmiş sonuçlar yeni kurallardan etkilenmez. Sürümler değiştirilmez; değişiklik yeni sürümdür.
/// </summary>
public class GradingRuleSet : BaseEntity
{
    public Guid FacultyId { get; set; }
    public Faculty Faculty { get; set; } = null!;

    /// <summary>Fakülte içinde 1'den başlayan sürüm numarası.</summary>
    public int Version { get; set; }

    /// <summary>Yürürlük dönemi: bu dönem ve sonraki açık dönemler bu sürümü kullanır (ilk sürümde boş).</summary>
    public Guid? EffectiveFromTermId { get; set; }

    /// <summary>Yürürlük tarihi (yönerge: "yürürlük tarihi ve dönem belirtilerek sürümlenir"). İlk sürümde boş.</summary>
    public DateOnly? EffectiveDate { get; set; }

    /// <summary>Değişikliğin gerekçesi.</summary>
    public string Note { get; set; } = string.Empty;

    public Guid? CreatedByUserId { get; set; }

    /// <summary>Harf notu aralıkları, JSON: [{"letter":"AA","min":90,"coefficient":4.0}, ...] (yüksekten düşüğe).</summary>
    public string LetterGrades { get; set; } = "[]";

    /// <summary>Dönem sonunda başarılı sayılan en düşük harf (örn. DD).</summary>
    public string PassingLetter { get; set; } = "DD";

    /// <summary>Sınav bazında başarılı sayılmak için gereken en düşük puan (100 üzerinden).</summary>
    public decimal PassingScore { get; set; } = 50;

    /// <summary>Final/bütünleme sınavından alınması gereken en düşük puan; altı en düşük harf.</summary>
    public decimal MinFinalScore { get; set; } = 50;

    /// <summary>Yeni derslerde varsayılan vize ağırlığı (yüzde); varsayılan plandaki vize payıyla aynı tutulur.</summary>
    public int DefaultMidtermWeight { get; set; } = 40;

    /// <summary>
    /// Yeni derslerin varsayılan değerlendirme planı (jsonb): [{"type":"Midterm","weight":40,"count":1},...].
    /// Boşsa vize <see cref="DefaultMidtermWeight"/> + final.
    /// </summary>
    public string? DefaultAssessmentPlan { get; set; }

    /// <summary>Öğrenme çıktısı başarısı bu yüzdenin altındaysa "Yetersiz".</summary>
    public decimal OutcomeWeakThreshold { get; set; } = 50;

    /// <summary>Öğrenme çıktısı başarısı bu yüzde ve üstündeyse "Yeterli" (arası "Gelişmeli").</summary>
    public decimal OutcomeGoodThreshold { get; set; } = 70;
}
