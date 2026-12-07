using System.Text.Json;
using Sds.Core.Entities;

namespace Sds.Application.Grading;

/// <summary>
/// Harf notu ve başarı kuralları. Varsayılanlar Selçuk Üniversitesi önlisans/lisans yönetmeliğine göredir.
/// Fakültenin geçerli kuralları sürümlü olarak <see cref="GradingRuleSet"/>'te tutulur (bkz. <see cref="FromRuleSet"/>);
/// "Grading" ayar bölümü yalnızca ilk sürümün varsayılanlarını verir.
/// </summary>
public class GradingPolicy
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static readonly IReadOnlyList<LetterGradeBand> DefaultLetterGrades =
    [
        new("AA", 90, 4.0m), new("BA", 85, 3.5m), new("BB", 80, 3.0m), new("CB", 75, 2.5m), new("CC", 70, 2.0m),
        new("DC", 60, 1.5m), new("DD", 50, 1.0m), new("FD", 40, 0.5m), new("FF", 0, 0m)
    ];

    /// <summary>Sınav bazında başarılı sayılmak için gereken en düşük puan (100 üzerinden).</summary>
    public decimal PassingScore { get; set; } = 50;

    /// <summary>Dönem notunda final ya da bütünleme sınavından alınması gereken en düşük puan; altı FF.</summary>
    public decimal MinFinalScore { get; set; } = 50;

    /// <summary>Dönem sonunda başarılı sayılan en düşük harf notu.</summary>
    public string PassingLetter { get; set; } = "DD";

    /// <summary>Yüksekten düşüğe harf notu aralıkları; boşsa <see cref="DefaultLetterGrades"/>.</summary>
    public List<LetterGradeBand>? LetterGrades { get; set; }

    /// <summary>Yeni derslerde varsayılan vize ağırlığı (yüzde).</summary>
    public int DefaultMidtermWeight { get; set; } = 40;

    /// <summary>Yeni derslerin varsayılan değerlendirme planı; boşsa vize <see cref="DefaultMidtermWeight"/> + final.</summary>
    public IReadOnlyList<AssessmentComponent>? DefaultPlan { get; set; }

    public IReadOnlyList<AssessmentComponent> EffectiveDefaultPlan =>
        DefaultPlan is { Count: > 0 } p ? p : AssessmentPlan.Legacy(DefaultMidtermWeight);

    /// <summary>Öğrenme çıktısı başarısı bunun altındaysa "Yetersiz".</summary>
    public decimal OutcomeWeakThreshold { get; set; } = 50;

    /// <summary>Öğrenme çıktısı başarısı bu ve üstündeyse "Yeterli"; arası "Gelişmeli".</summary>
    public decimal OutcomeGoodThreshold { get; set; } = 70;

    /// <summary>Hangi kural sürümünden geldiği (0: ayar dosyası varsayılanı).</summary>
    public int Version { get; set; }

    /// <summary>Öğrenme çıktısı başarı düzeyi.</summary>
    public string OutcomeLevel(decimal success) =>
        success < OutcomeWeakThreshold ? "Yetersiz" : success < OutcomeGoodThreshold ? "Gelişmeli" : "Yeterli";

    public static GradingPolicy FromRuleSet(GradingRuleSet r) => new()
    {
        Version = r.Version,
        LetterGrades = JsonSerializer.Deserialize<List<LetterGradeBand>>(r.LetterGrades, Json),
        PassingLetter = r.PassingLetter,
        PassingScore = r.PassingScore,
        MinFinalScore = r.MinFinalScore,
        DefaultMidtermWeight = r.DefaultMidtermWeight,
        DefaultPlan = AssessmentPlan.Read(r.DefaultAssessmentPlan, r.DefaultMidtermWeight),
        OutcomeWeakThreshold = r.OutcomeWeakThreshold,
        OutcomeGoodThreshold = r.OutcomeGoodThreshold
    };

    /// <summary>Kuralları bir sürüm kaydına yazar (sürüm numarası, fakülte ve gerekçe çağıran tarafından verilir).</summary>
    public void WriteTo(GradingRuleSet r)
    {
        r.LetterGrades = SerializeBands(Bands);
        r.PassingLetter = PassingLetter;
        r.PassingScore = PassingScore;
        r.MinFinalScore = MinFinalScore;
        var plan = EffectiveDefaultPlan;
        r.DefaultAssessmentPlan = AssessmentPlan.Serialize(plan);
        r.DefaultMidtermWeight = AssessmentPlan.MidtermWeightOf(plan);
        r.OutcomeWeakThreshold = OutcomeWeakThreshold;
        r.OutcomeGoodThreshold = OutcomeGoodThreshold;
    }

    public static string SerializeBands(IEnumerable<LetterGradeBand> bands) => JsonSerializer.Serialize(bands, Json);

    public IReadOnlyList<LetterGradeBand> Bands =>
        LetterGrades is { Count: > 0 } custom ? custom.OrderByDescending(b => b.Min).ToList() : DefaultLetterGrades;

    /// <summary>100 üzerinden puanın harf karşılığı (puan tam sayıya yuvarlanır).</summary>
    public string Letter(decimal score)
    {
        var rounded = decimal.Round(score, 0, MidpointRounding.AwayFromZero);
        return Bands.FirstOrDefault(b => rounded >= b.Min)?.Letter ?? Bands[^1].Letter;
    }

    /// <summary>Sınav puanının harf karşılığı; puan sınavın toplam puanına göre 100'e ölçeklenir.</summary>
    public string Letter(decimal score, decimal maxScore) => Letter(maxScore == 100 || maxScore <= 0 ? score : score * 100 / maxScore);

    public bool IsPassingLetter(string letter)
    {
        var bands = Bands;
        var index = bands.ToList().FindIndex(b => b.Letter == letter);
        var passing = bands.ToList().FindIndex(b => b.Letter == PassingLetter);
        return index >= 0 && (passing < 0 || index <= passing);
    }
}

public record LetterGradeBand(string Letter, decimal Min, decimal Coefficient)
{
    public LetterGradeBand() : this("", 0, 0) { }
}
