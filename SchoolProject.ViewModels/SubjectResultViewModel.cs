
namespace SchoolProject.ViewModels
{
    public class SubjectResultViewModel
    {
        public int SubjectId { get; set; }

        public string SubjectName { get; set; } = string.Empty;

        public int Credits { get; set; }

        public double TotalScore { get; set; }

        public string LetterGrade { get; set; } = string.Empty;

        public double Gpa { get; set; }

        public bool IsPassed { get; set; }

        public bool HasFinalizedScore { get; set; }
    }
}
