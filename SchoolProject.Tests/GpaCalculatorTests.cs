using SchoolProject.Utilities;
using Xunit;

public class GpaCalculatorTests
{
    [Fact]
    public void WeightedByCreditsIncludingFailedSubjects()
    {
        var result = GpaCalculator.Calculate(new[] { (3, 9.0, 4.0), (2, 3.0, 0.0) });
        Assert.Equal((6.6, 2.4, 5, 3), result);
    }

    [Fact]
    public void EmptyResultsReturnZero()
        => Assert.Equal((0.0, 0.0, 0, 0), GpaCalculator.Calculate(Array.Empty<(int, double, double)>()));

    [Fact]
    public void MinimumPassingGradeCountsCredits()
        => Assert.Equal(2, GpaCalculator.Calculate(new[] { (2, 4.0, 1.0) }).PassedCredits);

    [Fact]
    public void RetakesPreferHighestGpaThenScore()
    {
        var rows = new[] { (Id: 1, Gpa: 3.0, Score: 7.0), (Id: 1, Gpa: 4.0, Score: 8.5),
            (Id: 1, Gpa: 4.0, Score: 9.0), (Id: 2, Gpa: 0.0, Score: 3.0) };
        var best = GpaCalculator.BestAttempts(rows, x => x.Id, x => x.Gpa, x => x.Score).ToArray();
        Assert.Equal(2, best.Length);
        Assert.Equal(9.0, best.Single(x => x.Id == 1).Score);
        Assert.Equal(0.0, best.Single(x => x.Id == 2).Gpa);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void RequiresEveryEnrollmentFinalized(int count, bool expected)
        => Assert.Equal(expected, GpaCalculator.AllFinalized(new[] { 1, 2 }, id => id <= count));

    [Fact]
    public void EmptySemesterIsNotCompleted()
        => Assert.False(GpaCalculator.AllFinalized(Array.Empty<int>(), _ => true));
}
