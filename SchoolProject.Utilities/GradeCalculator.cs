namespace SchoolProject.Utilities;

public static class GradeCalculator
{
    // Inputs are validated by the calling academic workflow.
    public static double Total(double attendance, double quiz, double midterm, double final,
        decimal attendanceWeight, decimal quizWeight, decimal midtermWeight, decimal finalWeight)
        => Math.Round(attendance * (double)attendanceWeight / 100
            + quiz * (double)quizWeight / 100
            + midterm * (double)midtermWeight / 100
            + final * (double)finalWeight / 100, 2);

    public static (string LetterGrade, double GPA) Convert(double score) => score switch
    {
        >= 8.5 => ("A", 4.0),
        >= 8.0 => ("B+", 3.5),
        >= 7.0 => ("B", 3.0),
        >= 6.5 => ("C+", 2.5),
        >= 5.5 => ("C", 2.0),
        >= 5.0 => ("D+", 1.5),
        >= 4.0 => ("D", 1.0),
        _ => ("F", 0.0)
    };
}
