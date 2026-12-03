namespace SchoolProject.ViewModels
{
    // Một môn trong học kỳ
    public class SubjectResultViewModel
    {
        public int SubjectId { get; set; }

        public string SubjectName { get; set; } = string.Empty;

        public int Credits { get; set; }

        // Điểm tổng kết hệ 10
        public double TotalScore { get; set; }

        public string LetterGrade { get; set; } = string.Empty;

        // Điểm hệ 4 của môn
        public double Gpa { get; set; }

        public bool IsPassed { get; set; }
    }

    // Kết quả một học kỳ
    public class SemesterResultViewModel
    {
        public int SessionId { get; set; }

        public string SessionName { get; set; } = string.Empty;

        public string AcademicYear { get; set; } = string.Empty;

        public int SemesterNumber { get; set; }

        // Điểm trung bình học kỳ hệ 10 (có trọng số tín chỉ)
        public double Average10 { get; set; }

        // GPA học kỳ hệ 4 (có trọng số tín chỉ)
        public double Gpa4 { get; set; }

        // Tổng tín chỉ đã có điểm chốt trong kỳ
        public int TotalCredits { get; set; }

        // Tín chỉ của các môn đạt
        public int PassedCredits { get; set; }

        public List<SubjectResultViewModel> Subjects { get; set; } = new();
    }

    // Bảng điểm toàn khóa
    public class TranscriptViewModel
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = string.Empty;

        public List<SemesterResultViewModel> Semesters { get; set; } = new();

        // Điểm trung bình tích lũy hệ 10
        public double CumulativeAverage10 { get; set; }

        // GPA tích lũy hệ 4
        public double CumulativeGpa4 { get; set; }

        public int CumulativeCredits { get; set; }

        public int CumulativePassedCredits { get; set; }
    }
}