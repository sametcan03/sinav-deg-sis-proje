using Sds.Application.Grading;

namespace Sds.Application.Tests;

public class GradingPolicyTests
{
    private readonly GradingPolicy _policy = new();

    [Theory]
    [InlineData(100, "AA")]
    [InlineData(90, "AA")]
    [InlineData(89.5, "AA")] // tam sayıya yukarı yuvarlanır
    [InlineData(89.49, "BA")]
    [InlineData(85, "BA")]
    [InlineData(80, "BB")]
    [InlineData(75, "CB")]
    [InlineData(70, "CC")]
    [InlineData(60, "DC")]
    [InlineData(59.5, "DC")]
    [InlineData(50, "DD")]
    [InlineData(49.5, "DD")]
    [InlineData(49.4, "FD")]
    [InlineData(40, "FD")]
    [InlineData(39.9, "FD")] // 40'a yuvarlanır
    [InlineData(39.4, "FF")]
    [InlineData(0, "FF")]
    public void Letter_uses_default_bands_with_rounding(decimal score, string expected) =>
        Assert.Equal(expected, _policy.Letter(score));

    [Theory]
    [InlineData(45, 50, "AA")] // 50 üzerinden 45 = 100 üzerinden 90
    [InlineData(24, 50, "FD")] // 48
    [InlineData(30, 40, "CB")] // 75
    public void Letter_scales_to_100(decimal score, decimal max, string expected) =>
        Assert.Equal(expected, _policy.Letter(score, max));

    [Fact]
    public void Letter_with_max_100_is_unscaled() =>
        Assert.Equal(_policy.Letter(72), _policy.Letter(72, 100));

    [Theory]
    [InlineData("AA", true)]
    [InlineData("DC", true)]
    [InlineData("DD", true)]
    [InlineData("FD", false)]
    [InlineData("FF", false)]
    [InlineData("XX", false)]
    public void Passing_letter_is_DD_or_better(string letter, bool passing) =>
        Assert.Equal(passing, _policy.IsPassingLetter(letter));

    [Fact]
    public void Custom_bands_replace_defaults_and_are_sorted()
    {
        var policy = new GradingPolicy
        {
            PassingLetter = "G",
            LetterGrades = [new("K", 0, 0), new("P", 85, 4), new("G", 60, 2)]
        };

        Assert.Equal(["P", "G", "K"], policy.Bands.Select(b => b.Letter));
        Assert.Equal("P", policy.Letter(90));
        Assert.Equal("G", policy.Letter(60));
        Assert.Equal("K", policy.Letter(59));
        Assert.True(policy.IsPassingLetter("G"));
        Assert.False(policy.IsPassingLetter("K"));
    }
}
