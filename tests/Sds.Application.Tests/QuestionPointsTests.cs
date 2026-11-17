using Sds.Application.Grading;
using Sds.Core.Entities;

namespace Sds.Application.Tests;

public class QuestionPointsTests
{
    private static List<ExamQuestion> Questions(params decimal[] points) =>
        points.Select((p, i) => new ExamQuestion { Number = i + 1, MaxPoints = p }).ToList();

    [Fact]
    public void Dynamic_distribution_splits_max_score_equally()
    {
        var exam = new Exam { MaxScore = 100, DistributePointsDynamically = true };

        var points = GradingService.QuestionPoints(exam, Questions(0, 0, 0, 0), []);

        Assert.All(points.Values, p => Assert.Equal(25m, p));
    }

    [Fact]
    public void Dynamic_distribution_gives_canceled_points_to_remaining_questions()
    {
        var exam = new Exam { MaxScore = 100, DistributePointsDynamically = true };

        var points = GradingService.QuestionPoints(exam, Questions(0, 0, 0, 0, 0), [2]);

        Assert.Equal(0m, points[2]);
        Assert.All(points.Where(p => p.Key != 2), p => Assert.Equal(25m, p.Value));
        Assert.Equal(100m, points.Values.Sum());
    }

    [Fact]
    public void Fixed_points_are_kept_even_when_canceled()
    {
        var exam = new Exam { MaxScore = 100, DistributePointsDynamically = false };

        var points = GradingService.QuestionPoints(exam, Questions(10, 20, 30, 40), [3]);

        Assert.Equal([10m, 20m, 30m, 40m], points.OrderBy(p => p.Key).Select(p => p.Value));
    }

    [Fact]
    public void All_questions_canceled_falls_back_to_equal_split()
    {
        var exam = new Exam { MaxScore = 60, DistributePointsDynamically = true };

        var points = GradingService.QuestionPoints(exam, Questions(0, 0, 0), [1, 2, 3]);

        Assert.All(points.Values, p => Assert.Equal(20m, p));
    }

    [Fact]
    public void Canceled_questions_are_read_from_every_booklet_by_question_number()
    {
        var a = new BookletKey("A", ["A", "", "C"], [1, 2, 3]);
        var b = new BookletKey("B", ["C", "A", "B"], [3, 1, 2]);
        var c = new BookletKey("C", ["", "A", "B"], [3, 1, 2]);

        Assert.Equal([2], GradingService.CanceledQuestions([a, b]));
        Assert.Equal([2, 3], GradingService.CanceledQuestions([a, c]).Order());
    }

    [Fact]
    public void Booklet_key_maps_positions_to_question_numbers()
    {
        var b = new BookletKey("B", ["C", "A", "D", "B"], [3, 1, 4, 2]);

        var byQuestion = b.CorrectByQuestion();

        Assert.Equal("A", byQuestion[1]);
        Assert.Equal("B", byQuestion[2]);
        Assert.Equal("C", byQuestion[3]);
        Assert.Equal("D", byQuestion[4]);
    }

    [Fact]
    public void Booklet_letters_follow_booklet_count() =>
        Assert.Equal(["A", "B", "C"], GradingService.Booklets(new Exam { BookletCount = 3 }));
}
