namespace SchoolProject.Utilities;

public static class StudyLevelCalculator
{
    public static int AccumulatedCredits(IEnumerable<int> passedSubjectIds, IReadOnlyDictionary<int, int> curriculumCredits) =>
        passedSubjectIds.Distinct().Sum(id => Math.Max(0, curriculumCredits.GetValueOrDefault(id)));

    // N / (total / duration), using integer arithmetic to avoid rounding thresholds.
    public static int Calculate(int accumulated, int required, int duration)
    {
        if (accumulated < 0 || required <= 0 || duration <= 0)
            throw new ArgumentOutOfRangeException(nameof(required));
        return (int)Math.Min(duration, 1L + (long)accumulated * duration / required);
    }
}
