using SchoolProject.Utilities;
using Xunit;

public class GradeCalculatorTests
{
    [Theory]
    [InlineData(10, "A", 4)]
    [InlineData(8.5, "A", 4)]
    [InlineData(8.49, "B+", 3.5)]
    [InlineData(8, "B+", 3.5)]
    [InlineData(7.99, "B", 3)]
    [InlineData(7, "B", 3)]
    [InlineData(6.99, "C+", 2.5)]
    [InlineData(6.5, "C+", 2.5)]
    [InlineData(6.49, "C", 2)]
    [InlineData(5.5, "C", 2)]
    [InlineData(5.49, "D+", 1.5)]
    [InlineData(5, "D+", 1.5)]
    [InlineData(4.99, "D", 1)]
    [InlineData(4, "D", 1)]
    [InlineData(3.99, "F", 0)]
    [InlineData(0, "F", 0)]
    public void GradeBoundaries(double score, string letter, double gpa)
        => Assert.Equal((letter, gpa), GradeCalculator.Convert(score));

    [Fact]
    public void DefaultWeights() => Assert.Equal(7.0, GradeCalculator.Total(10, 8, 6, 6.5, 10, 20, 30, 40));

    [Fact]
    public void NoAttendance() => Assert.Equal(8.0, GradeCalculator.Total(0, 10, 8, 7, 0, 20, 40, 40));

    [Fact]
    public void RoundBeforeConversion()
    {
        var total = GradeCalculator.Total(0, 0, 0, 8.496, 0, 0, 0, 100);
        Assert.Equal(8.5, total);
        Assert.Equal(("A", 4.0), GradeCalculator.Convert(total));
    }
}
