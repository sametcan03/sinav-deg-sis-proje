using Sds.Application.Grading;
using Sds.Core.Enums;

namespace Sds.Application.Reports;

/// <summary>Bir öğrencinin dönem notu: hangi sınavın final yerine sayıldığı, ağırlıklı puan, harf ve açıklama.</summary>
public record TermGradeResult(string? Used, decimal? Final, decimal Weighted, string Letter, string? Note);

public static class TermGrade
{
    /// <summary>Vize + final planı (eski çağrı biçimi).</summary>
    public static TermGradeResult Compute(decimal? midterm, decimal? final, decimal? makeup, decimal midtermWeight, GradingPolicy policy) =>
        Compute(AssessmentPlan.Read(null, (int)midtermWeight),
            new Dictionary<ExamType, decimal?> { [ExamType.Midterm] = midterm, [ExamType.Final] = final, [ExamType.Makeup] = makeup },
            policy);

    /// <summary>
    /// Değerlendirme planına göre dönem notu. Puanlar 100 üzerindendir; null = girmedi (0 sayılır).
    /// Bütünlemeye girdiyse final yerine bütünleme sayılır. Planda final varsa: final/bütünlemeye girmeyen ya da
    /// bu sınavdan en düşük puanın altında kalan öğrenci en düşük harfi alır. Finalsiz planda (ör. proje ağırlıklı)
    /// harf yalnızca ağırlıklı nota göredir.
    /// </summary>
    public static TermGradeResult Compute(IReadOnlyList<AssessmentComponent> plan, IReadOnlyDictionary<ExamType, decimal?> scores,
        GradingPolicy policy)
    {
        decimal? Score(ExamType t) => scores.TryGetValue(t, out var s) ? s : null;
        var final = Score(ExamType.Final);
        var makeup = Score(ExamType.Makeup);
        var (used, counted) = makeup is not null ? ("Makeup", makeup) : final is not null ? ("Final", final) : ((string?)null, (decimal?)null);

        var sum = plan.Sum(c => (c.Type == ExamType.Final ? counted ?? 0 : Score(c.Type) ?? 0) * c.Weight);
        var weighted = decimal.Round(sum / 100, 2);

        if (plan.All(c => c.Type != ExamType.Final))
            return new TermGradeResult(null, null, weighted, policy.Letter(weighted), null);
        if (counted is null)
            return new TermGradeResult(used, counted, weighted, policy.Bands[^1].Letter, "Final ya da bütünleme sınavına girmedi.");
        if (counted < policy.MinFinalScore)
            return new TermGradeResult(used, counted, weighted, policy.Bands[^1].Letter,
                $"Final/bütünleme puanı {policy.MinFinalScore:0.##} altında.");
        return new TermGradeResult(used, counted, weighted, policy.Letter(weighted), null);
    }
}
