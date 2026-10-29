namespace Sds.Application.Grading;

/// <summary>
/// Optik okuyucunun yanlış okuduğu kayıtlar için sınıf listesinden öneri bulur: öğrenci numarası birkaç
/// hane farklı (ör. 003311079 / 203311079) ya da ad soyad benzer olan öğrenci.
/// </summary>
public static class StudentMatcher
{
    /// <summary>Bu skorun altındaki benzerlikler önerilmez (0..1).</summary>
    public const double MinScore = 0.6;

    public record Candidate(Guid StudentId, string StudentNo, string FullName);

    public static (Candidate Student, double Score)? Suggest(string studentNo, string fullName, IEnumerable<Candidate> candidates)
    {
        var name = SheetTable.Normalize(fullName);
        (Candidate, double)? best = null;
        foreach (var c in candidates)
        {
            var noScore = studentNo.Length > 0 && c.StudentNo.Length == studentNo.Length
                ? 1 - (double)Distance(studentNo, c.StudentNo) / studentNo.Length
                : 0;
            var nameScore = name.Length > 0 ? Similarity(name, SheetTable.Normalize(c.FullName)) : 0;
            // Ad tutuyorsa numaradaki 1-2 hane farkı okuma hatasıdır; ad okunamadıysa numara benzerliği yeterli olmalı.
            var score = name.Length > 0 ? 0.6 * nameScore + 0.4 * noScore : noScore * 0.9;
            if (score >= MinScore && (best is null || score > best.Value.Item2))
                best = (c, score);
        }
        return best;
    }

    private static double Similarity(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0)
            return 0;
        return 1 - (double)Distance(a, b) / Math.Max(a.Length, b.Length);
    }

    private static int Distance(string a, string b)
    {
        var prev = new int[b.Length + 1];
        var curr = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) prev[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= b.Length; j++)
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, curr) = (curr, prev);
        }
        return prev[b.Length];
    }
}
