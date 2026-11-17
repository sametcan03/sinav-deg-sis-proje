using Sds.Application.Grading;

namespace Sds.Application.Reports;

/// <summary>Bir öğrencinin dönem notu: hangi sınavın final yerine sayıldığı, ağırlıklı puan, harf ve açıklama.</summary>
public record TermGradeResult(string? Used, decimal? Final, decimal Weighted, string Letter, string? Note);

public static class TermGrade
{
    /// <summary>
    /// Puanlar 100 üzerindendir; null = sınava girmedi. Bütünlemeye girdiyse final yerine bütünleme sayılır.
    /// Final/bütünlemeye girmeyen ya da bu sınavdan en düşük puanın altında kalan öğrenci en düşük harfi alır.
    /// </summary>
    public static TermGradeResult Compute(decimal? midterm, decimal? final, decimal? makeup, decimal midtermWeight, GradingPolicy policy)
    {
        var (used, counted) = makeup is not null ? ("Makeup", makeup) : final is not null ? ("Final", final) : ((string?)null, (decimal?)null);
        var weighted = decimal.Round(((midterm ?? 0) * midtermWeight + (counted ?? 0) * (100 - midtermWeight)) / 100, 2);

        if (counted is null)
            return new TermGradeResult(used, counted, weighted, policy.Bands[^1].Letter, "Final ya da bütünleme sınavına girmedi.");
        if (counted < policy.MinFinalScore)
            return new TermGradeResult(used, counted, weighted, policy.Bands[^1].Letter,
                $"Final/bütünleme puanı {policy.MinFinalScore:0.##} altında.");
        return new TermGradeResult(used, counted, weighted, policy.Letter(weighted), null);
    }
}
