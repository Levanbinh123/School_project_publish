using SchoolProject.Utilities;
using Xunit;
public class StudyLevelCalculatorTests
{
    [Theory]
    [InlineData(0,132,4,1)]
    [InlineData(32,132,4,1)]
    [InlineData(33,132,4,2)]
    [InlineData(66,132,4,3)]
    [InlineData(99,132,4,4)]
    [InlineData(132,132,4,4)]
    [InlineData(35,121,4,2)]
    [InlineData(30,121,4,1)]
    [InlineData(31,121,4,2)]
    [InlineData(90,150,5,4)]
    public void CreditThresholds(int n,int total,int years,int expected) =>
        Assert.Equal(expected, StudyLevelCalculator.Calculate(n,total,years));
    [Fact]
    public void DuplicateAttemptsAndOutsideCurriculum()
    {
        Assert.Equal(7, StudyLevelCalculator.AccumulatedCredits(new[] { 1, 1, 2, 99 }, new Dictionary<int, int> { [1] = 3, [2] = 4 }));
    }
    [Fact]
    public void BatchOf1000()
    {
        var rows = Enumerable.Range(0, 1000).Select(i => StudyLevelCalculator.Calculate(i % 133, 132, 4)).ToList();
        Assert.Equal(1000, rows.Count);
        Assert.All(rows, level => Assert.InRange(level, 1, 4));
        Assert.Equal(rows, Enumerable.Range(0, 1000).Select(i => StudyLevelCalculator.Calculate(i % 133, 132, 4)).ToList());
    }
    [Fact]
    public void InvalidPolicy() => Assert.Throws<ArgumentOutOfRangeException>(() => StudyLevelCalculator.Calculate(10,0,4));
}
