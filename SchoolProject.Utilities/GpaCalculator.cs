namespace SchoolProject.Utilities;

public static class GpaCalculator
{
    public static bool AllFinalized(IEnumerable<int> enrollIds, Func<int, bool> hasScore)
    {
        var ids = enrollIds.ToList();
        return ids.Count > 0 && ids.All(hasScore);
    }

    public static IEnumerable<T> BestAttempts<T>(IEnumerable<T> rows,
        Func<T, int> subject, Func<T, double> gpa, Func<T, double> score)
        => rows.GroupBy(subject).Select(g => g.OrderByDescending(gpa)
            .ThenByDescending(score).First());

    public static (double Average10, double Gpa4, int Credits, int PassedCredits)
        Calculate(IEnumerable<(int Credits, double Score, double Gpa)> rows)
    {
        var list = rows.ToList();
        int credits = list.Sum(x => x.Credits);
        if (credits <= 0) return (0, 0, 0, 0);
        return (Math.Round(list.Sum(x => x.Score * x.Credits) / credits, 2),
            Math.Round(list.Sum(x => x.Gpa * x.Credits) / credits, 2),
            credits, list.Where(x => x.Gpa >= 1.0).Sum(x => x.Credits));
    }
}
