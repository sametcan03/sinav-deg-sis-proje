using Sds.Application.Grading;
using Sds.Application.Reports;

namespace Sds.Application.Tests;

public class TermGradeTests
{
    private readonly GradingPolicy _policy = new();

    [Fact]
    public void Weighted_score_uses_midterm_weight()
    {
        var r = TermGrade.Compute(40, 70, null, 40, _policy);

        Assert.Equal(58m, r.Weighted); // 40 × 0,4 + 70 × 0,6
        Assert.Equal("Final", r.Used);
        Assert.Equal("DD", r.Letter);
        Assert.Null(r.Note);
    }

    [Fact]
    public void Makeup_replaces_final()
    {
        var r = TermGrade.Compute(40, 30, 80, 40, _policy);

        Assert.Equal("Makeup", r.Used);
        Assert.Equal(80m, r.Final);
        Assert.Equal(64m, r.Weighted);
        Assert.Equal("DC", r.Letter);
    }

    [Fact]
    public void Final_below_minimum_is_FF_regardless_of_average()
    {
        var r = TermGrade.Compute(100, 49, null, 40, _policy);

        Assert.Equal("FF", r.Letter);
        Assert.NotNull(r.Note);
    }

    [Fact]
    public void Final_exactly_at_minimum_passes_the_threshold()
    {
        var r = TermGrade.Compute(50, 50, null, 40, _policy);

        Assert.Equal("DD", r.Letter);
    }

    [Fact]
    public void Missing_final_and_makeup_is_FF()
    {
        var r = TermGrade.Compute(90, null, null, 40, _policy);

        Assert.Null(r.Used);
        Assert.Equal("FF", r.Letter);
        Assert.Equal(36m, r.Weighted);
    }

    [Fact]
    public void Missing_midterm_counts_as_zero()
    {
        var r = TermGrade.Compute(null, 100, null, 40, _policy);

        Assert.Equal(60m, r.Weighted);
        Assert.Equal("DC", r.Letter);
    }

    [Fact]
    public void Weighted_score_rounds_up_to_letter_boundary()
    {
        var r = TermGrade.Compute(89.5m, 89.5m, null, 40, _policy);

        Assert.Equal(89.5m, r.Weighted);
        Assert.Equal("AA", r.Letter);
    }

    [Fact]
    public void Custom_minimum_final_score_is_respected()
    {
        var policy = new GradingPolicy { MinFinalScore = 40 };

        Assert.Equal("DD", TermGrade.Compute(70, 45, null, 40, policy).Letter); // 55
        Assert.Equal("FF", TermGrade.Compute(70, 39, null, 40, policy).Letter);
    }
}
