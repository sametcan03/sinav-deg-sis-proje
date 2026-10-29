namespace Sds.Application.Grading;

/// <summary>
/// Harf notu ve başarı kuralları. Varsayılanlar Selçuk Üniversitesi önlisans/lisans yönetmeliğine göredir;
/// "Grading" ayar bölümüyle değiştirilebilir.
/// </summary>
public class GradingPolicy
{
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
