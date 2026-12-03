
namespace SchoolProject.ViewModels
{
    public class SemesterResultViewModel
    {
        public int SessionId { get; set; }

        public string SessionName { get; set; } = string.Empty;

        public string AcademicYear { get; set; } = string.Empty;

        public int SemesterNumber { get; set; }

        public double Average10 { get; set; }

        public double Gpa4 { get; set; }

        public int TotalCredits { get; set; }

        public int FinalizedCredits { get; set; }

        public int PassedCredits { get; set; }

        public bool IsCompleted { get; set; }

        public string Message { get; set; } = string.Empty;

        public List<SubjectResultViewModel> Subjects { get; set; } = new();
    }
}
