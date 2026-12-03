using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    // Một dòng điểm đã chốt của sinh viên (dùng nội bộ để tính toán)
    internal sealed class GpaScoreRow
    {
        public int SessionId { get; set; }
        public string SessionName { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public int SemesterNumber { get; set; }
        public DateTime SessionStart { get; set; }

        public int SubjectId { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public int Credits { get; set; }

        public double TotalScore { get; set; }
        public string LetterGrade { get; set; } = string.Empty;
        public double Gpa { get; set; }
    }

    public class GpaService : IGpaService
    {
        // Điểm chữ D (GPA 1.0) trở lên là đạt.
        // Khớp với ConvertGrade trong StudentScoreService (D = 4.0 điểm hệ 10).
        private const double PassGpa = 1.0;

        private readonly IUnitOfWork _unitOfWork;

        public GpaService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        // =====================================================
        // 1. SINH VIÊN TỰ XEM
        // =====================================================

        public async Task<SemesterResultViewModel> GetMySemesterResult(
            string userId,
            int sessionId)
        {
            var student = await GetStudentByUser(userId);

            return await GetSemesterResult(student.Id, sessionId);
        }

        public async Task<TranscriptViewModel> GetMyTranscript(
            string userId)
        {
            var student = await GetStudentByUser(userId);

            return await GetTranscript(student.Id);
        }

        // =====================================================
        // 2. KẾT QUẢ MỘT HỌC KỲ
        // =====================================================

        public async Task<SemesterResultViewModel> GetSemesterResult(
            int studentId,
            int sessionId)
        {
            var session = await _unitOfWork
                .GenericRepository<Session>()
                .GetByIdAsync(x => x.Id == sessionId);

            if (session == null)
                throw new Exception("Không tìm thấy học kỳ.");

            var rows = await LoadRows(studentId, sessionId);

            // Chưa có môn nào được chốt điểm trong kỳ này
            if (rows.Count == 0)
            {
                return new SemesterResultViewModel
                {
                    SessionId = session.Id,
                    SessionName = session.Name,
                    AcademicYear = session.AcademicYear,
                    SemesterNumber = session.SemesterNumber
                };
            }

            return BuildSemester(rows);
        }

        // =====================================================
        // 3. BẢNG ĐIỂM TOÀN KHÓA + GPA TÍCH LŨY
        // =====================================================

        public async Task<TranscriptViewModel> GetTranscript(int studentId)
        {
            var student = await _unitOfWork
                .GenericRepository<Student>()
                .GetByIdAsync(x => x.Id == studentId && !x.IsDeleted);

            if (student == null)
                throw new Exception("Không tìm thấy sinh viên.");

            var rows = await LoadRows(studentId, null);

            var semesters = rows
                .GroupBy(x => x.SessionId)
                .OrderBy(g => g.First().SessionStart)
                .Select(g => BuildSemester(g.ToList()))
                .ToList();

            // CHÍNH SÁCH HỌC LẠI: mỗi môn chỉ tính 1 lần trong GPA tích lũy,
            // lấy lần có điểm CAO NHẤT.
            // Muốn lấy lần học GẦN NHẤT thì đổi thành:
            //   g.OrderByDescending(x => x.SessionStart).First()
            var counted = rows
                .GroupBy(x => x.SubjectId)
                .Select(g => g
                    .OrderByDescending(x => x.Gpa)
                    .ThenByDescending(x => x.TotalScore)
                    .First())
                .ToList();

            var cumulative = Calculate(counted);

            return new TranscriptViewModel
            {
                StudentId = student.Id,
                StudentName = $"{student.LastName} {student.FirstName}".Trim(),
                Semesters = semesters,
                CumulativeAverage10 = cumulative.Average10,
                CumulativeGpa4 = cumulative.Gpa4,
                CumulativeCredits = cumulative.Credits,
                CumulativePassedCredits = cumulative.PassedCredits
            };
        }

        // =====================================================
        // 4. HÀM DÙNG CHUNG
        // =====================================================

        private async Task<Student> GetStudentByUser(string userId)
        {
            var student = await _unitOfWork
                .GenericRepository<Student>()
                .GetByIdAsync(x => x.KeyId == userId && !x.IsDeleted);

            if (student == null)
                throw new Exception("Không tìm thấy sinh viên.");

            return student;
        }

        // Chỉ lấy điểm ĐÃ CHỐT; bỏ đăng ký đã rút hoặc hết hạn thanh toán.
        // Môn rớt (Enroll.Status = Failed) vẫn được lấy để tính vào trung bình.
        private async Task<List<GpaScoreRow>> LoadRows(
            int studentId,
            int? sessionId)
        {
            return await _unitOfWork
                .GenericRepository<StudentScore>()
                .Query()
                .Where(x =>
                    x.IsFinalized &&
                    x.Enroll.StudentId == studentId &&
                    x.Enroll.Status != EnrollStatus.Dropped &&
                    x.Enroll.Status != EnrollStatus.PaymentExpired &&
                    (sessionId == null ||
                     x.Enroll.SessionId == sessionId))
                .Select(x => new GpaScoreRow
                {
                    SessionId = x.Enroll.SessionId,
                    SessionName = x.Enroll.Session!.Name,
                    AcademicYear = x.Enroll.Session!.AcademicYear,
                    SemesterNumber = x.Enroll.Session!.SemesterNumber,
                    SessionStart = x.Enroll.Session!.Start,

                    SubjectId = x.Enroll.SubjectId,
                    SubjectName = x.Enroll.Subject!.Name,
                    Credits = x.Enroll.Subject!.Credits,

                    TotalScore = x.TotalScore,
                    LetterGrade = x.LetterGrade,
                    Gpa = x.GPA
                })
                .ToListAsync();
        }

        // Trung bình có trọng số tín chỉ. Chỉ làm tròn ở kết quả cuối.
        private static (double Average10, double Gpa4, int Credits, int PassedCredits)
            Calculate(List<GpaScoreRow> rows)
        {
            int credits = rows.Sum(x => x.Credits);

            if (credits <= 0)
                return (0, 0, 0, 0);

            double average10 =
                rows.Sum(x => x.TotalScore * x.Credits) / credits;

            double gpa4 =
                rows.Sum(x => x.Gpa * x.Credits) / credits;

            int passedCredits = rows
                .Where(x => x.Gpa >= PassGpa)
                .Sum(x => x.Credits);

            return (
                Math.Round(average10, 2),
                Math.Round(gpa4, 2),
                credits,
                passedCredits);
        }

        // rows: toàn bộ dòng điểm của MỘT học kỳ (không rỗng)
        private static SemesterResultViewModel BuildSemester(
            List<GpaScoreRow> rows)
        {
            var first = rows[0];
            var result = Calculate(rows);

            return new SemesterResultViewModel
            {
                SessionId = first.SessionId,
                SessionName = first.SessionName,
                AcademicYear = first.AcademicYear,
                SemesterNumber = first.SemesterNumber,

                Average10 = result.Average10,
                Gpa4 = result.Gpa4,
                TotalCredits = result.Credits,
                PassedCredits = result.PassedCredits,

                Subjects = rows
                    .OrderBy(x => x.SubjectName)
                    .Select(x => new SubjectResultViewModel
                    {
                        SubjectId = x.SubjectId,
                        SubjectName = x.SubjectName,
                        Credits = x.Credits,
                        TotalScore = x.TotalScore,
                        LetterGrade = x.LetterGrade,
                        Gpa = x.Gpa,
                        IsPassed = x.Gpa >= PassGpa
                    })
                    .ToList()
            };
        }
    }
}