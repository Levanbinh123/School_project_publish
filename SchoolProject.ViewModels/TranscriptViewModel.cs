
namespace SchoolProject.ViewModels
{
    public class TranscriptViewModel
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = string.Empty;

        public List<SemesterResultViewModel> Semesters { get; set; } = new();

        public double CumulativeAverage10 { get; set; }

        public double CumulativeGpa4 { get; set; }

        public int CumulativeCredits { get; set; }

        public int CumulativePassedCredits { get; set; }
    }
}
