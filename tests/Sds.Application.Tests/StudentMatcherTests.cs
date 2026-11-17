using Sds.Application.Grading;

namespace Sds.Application.Tests;

public class StudentMatcherTests
{
    private static readonly StudentMatcher.Candidate Ayse = new(Guid.NewGuid(), "203301012", "Ayşe Yılmaz");
    private static readonly StudentMatcher.Candidate Mehmet = new(Guid.NewGuid(), "203301047", "Mehmet Kaya");
    private static readonly StudentMatcher.Candidate[] Roster = [Ayse, Mehmet];

    [Fact]
    public void Exact_number_and_name_match_with_full_score()
    {
        var m = StudentMatcher.Suggest("203301012", "AYSE YILMAZ", Roster);

        Assert.NotNull(m);
        Assert.Equal(Ayse, m.Value.Student);
        Assert.Equal(1.0, m.Value.Score, 3);
    }

    [Fact]
    public void One_misread_digit_still_matches_when_name_agrees()
    {
        var m = StudentMatcher.Suggest("203301072", "AYSE YILMAZ", Roster);

        Assert.Equal(Ayse, m?.Student);
        Assert.True(m!.Value.Score < 1.0);
    }

    [Fact]
    public void Unreadable_name_relies_on_number()
    {
        var m = StudentMatcher.Suggest("203301047", "", Roster);

        Assert.Equal(Mehmet, m?.Student);
    }

    [Fact]
    public void Unrelated_record_is_not_matched()
    {
        Assert.Null(StudentMatcher.Suggest("999999999", "ZEYNEP DEMIR", Roster));
    }

    [Fact]
    public void Number_of_different_length_does_not_count()
    {
        var m = StudentMatcher.Suggest("20330101", "", Roster);

        Assert.Null(m);
    }

    [Fact]
    public void Best_candidate_wins()
    {
        // Numara Mehmet'e bir hane yakın, ad Ayşe'ninki: ad ağırlığı daha yüksek.
        var m = StudentMatcher.Suggest("203301042", "AYSE YILMAZ", Roster);

        Assert.Equal(Ayse, m?.Student);
    }
}
