using SchoolProject.Utilities;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    // Một môn đăng ký hợp lệ của sinh viên
    internal sealed class EligibleEnrollRow
    {
        public int EnrollId { get; set; }

        public int SessionId { get; set; }
        public string SessionName { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public int SemesterNumber { get; set; }
        public DateTime SessionStart { get; set; }

        public int SubjectId { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public int Credits { get; set; }
    }

    // Điểm đã được giáo viên chốt
    internal sealed class FinalizedScoreRow
    {
        public int EnrollId { get; set; }

        public double TotalScore { get; set; }

        public string LetterGrade { get; set; } = string.Empty;

        public double Gpa { get; set; }
    }

    // Dòng điểm dùng để tính GPA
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
        // GPA từ 1.0 trở lên được xem là đạt.
        private const double PassGpa = 1.0;

        // Các trạng thái đăng ký được tính vào kết quả học tập.
        private static readonly EnrollStatus[] EligibleStatuses =
        {
            EnrollStatus.Approved,
            EnrollStatus.Completed,
            EnrollStatus.Failed
        };

        private readonly IUnitOfWork _unitOfWork;

        public GpaService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        // =====================================================
        // 1. SINH VIÊN TỰ XEM KẾT QUẢ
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
            // Kiểm tra sinh viên
            var student = await _unitOfWork
                .GenericRepository<Student>()
                .GetByIdAsync(x => x.Id == studentId && !x.IsDeleted);

            if (student == null)
                throw new Exception("Không tìm thấy sinh viên.");

            // Kiểm tra học kỳ
            var session = await _unitOfWork
                .GenericRepository<Session>()
                .GetByIdAsync(x => x.Id == sessionId, include: q => q.Include(x => x.AcademicYearInfo));

            if (session == null)
                throw new Exception("Không tìm thấy học kỳ.");

            // Bước 1: Lấy tất cả môn đăng ký hợp lệ
            var enrolls = await LoadEligibleEnrolls(studentId, sessionId);

            if (enrolls.Count == 0)
            {
                return new SemesterResultViewModel
                {
                    SessionId = session.Id,
                    SessionName = session.Name,
                    AcademicYear = session.AcademicYearInfo == null ? "" : $"{session.AcademicYearInfo.StartDate.Year}-{session.AcademicYearInfo.EndDate.Year}",
                    SemesterNumber = session.SemesterNumber,

                    IsCompleted = false,
                    Message = "Sinh viên không có môn đăng ký hợp lệ trong học kỳ này."
                };
            }

            // Bước 2: Lấy điểm đã chốt của các môn
            var enrollIds = enrolls
                .Select(x => x.EnrollId)
                .ToList();

            var scoreMap = await LoadFinalizedScores(enrollIds);

            // Bước 3: Đối chiếu và xây dựng kết quả
            return BuildSemester(enrolls, scoreMap);
        }

        // =====================================================
        // 3. BẢNG ĐIỂM TOÀN KHÓA
        // =====================================================

        public async Task<TranscriptViewModel> GetTranscript(int studentId)
        {
            var student = await _unitOfWork
                .GenericRepository<Student>()
                .GetByIdAsync(x => x.Id == studentId && !x.IsDeleted);

            if (student == null)
                throw new Exception("Không tìm thấy sinh viên.");

            // Lấy toàn bộ môn đăng ký hợp lệ của sinh viên
            var enrolls = await LoadEligibleEnrolls(studentId, null);

            var transcript = new TranscriptViewModel
            {
                StudentId = student.Id,
                StudentName = $"{student.LastName} {student.FirstName}".Trim()
            };

            if (enrolls.Count == 0)
                return transcript;

            // Lấy điểm chốt của toàn bộ môn
            var enrollIds = enrolls
                .Select(x => x.EnrollId)
                .ToList();

            var scoreMap = await LoadFinalizedScores(enrollIds);

            // Lưu những dòng điểm thuộc học kỳ đã hoàn tất
            var completedSemesterRows = new List<GpaScoreRow>();

            // Nhóm theo học kỳ
            var semesterGroups = enrolls
                .GroupBy(x => x.SessionId)
                .OrderBy(g => g.First().SessionStart).ThenBy(g => g.Key);

            foreach (var group in semesterGroups)
            {
                var semesterEnrolls = group.ToList();

                var semesterResult = BuildSemester(
                    semesterEnrolls,
                    scoreMap);

                transcript.Semesters.Add(semesterResult);

                // Chỉ tính GPA tích lũy từ học kỳ đã chốt đủ điểm
                if (semesterResult.IsCompleted)
                {
                    completedSemesterRows.AddRange(
                        BuildGpaRows(semesterEnrolls, scoreMap));
                }
            }

            // Không có học kỳ nào hoàn tất
            if (completedSemesterRows.Count == 0)
            {
                return transcript;
            }

            // Học lại và học cải thiện: chọn GPA tốt nhất rồi đến điểm hệ 10.
            // Nếu cả hai bằng nhau, giữ lần sớm hơn. Điểm từng học kỳ vẫn nguyên vẹn.
            var countedRows = GpaCalculator.BestAttempts(completedSemesterRows,
                x => x.SubjectId, x => x.Gpa, x => x.TotalScore).ToList();

            var selected = countedRows.Select(x => (x.SessionId, x.SubjectId)).ToHashSet();
            foreach (var term in transcript.Semesters.Where(x => x.IsCompleted))
            {
                foreach (var subject in term.Subjects)
                    subject.CountsTowardCumulative = selected.Contains((term.SessionId, subject.SubjectId));
            }

            var cumulative = Calculate(countedRows);

            transcript.CumulativeAverage10 = cumulative.Average10;
            transcript.CumulativeGpa4 = cumulative.Gpa4;
            transcript.CumulativeCredits = cumulative.Credits;
            transcript.CumulativePassedCredits = cumulative.PassedCredits;

            return transcript;
        }

        // =====================================================
        // 4. LẤY SINH VIÊN THEO USER ID
        // =====================================================

        private async Task<Student> GetStudentByUser(string userId)
        {
            var student = await _unitOfWork
                .GenericRepository<Student>()
                .GetByIdAsync(x =>
                    x.KeyId == userId &&
                    !x.IsDeleted);

            if (student == null)
                throw new Exception("Không tìm thấy sinh viên.");

            return student;
        }

        // =====================================================
        // 5. LẤY DANH SÁCH MÔN ĐĂNG KÝ HỢP LỆ
        // =====================================================

        private async Task<List<EligibleEnrollRow>> LoadEligibleEnrolls(
            int studentId,
            int? sessionId)
        {
            return await _unitOfWork
                .GenericRepository<Enroll>()
                .Query()
                .Where(x =>
                    x.StudentId == studentId &&
                    EligibleStatuses.Contains(x.Status) &&
                    (sessionId == null ||
                     x.SessionId == sessionId))
                .Select(x => new EligibleEnrollRow
                {
                    EnrollId = x.Id,

                    SessionId = x.SessionId,
                    SessionName = x.Session!.Name,
                    AcademicYear = x.Session!.AcademicYearInfo == null ? "" :
                        x.Session.AcademicYearInfo.StartDate.Year.ToString() + "-" +
                        x.Session.AcademicYearInfo.EndDate.Year.ToString(),
                    SemesterNumber = x.Session!.SemesterNumber,
                    SessionStart = x.Session!.Start,

                    SubjectId = x.SubjectId,
                    SubjectName = x.Subject!.Name,
                    Credits = x.Subject!.Credits
                })
                .ToListAsync();
        }

        // =====================================================
        // 6. LẤY ĐIỂM ĐÃ CHỐT
        // =====================================================

        private async Task<Dictionary<int, FinalizedScoreRow>>
            LoadFinalizedScores(List<int> enrollIds)
        {
            if (enrollIds.Count == 0)
                return new Dictionary<int, FinalizedScoreRow>();

            var scores = await _unitOfWork
                .GenericRepository<StudentScore>()
                .Query()
                .Where(x =>
                    x.IsFinalized &&
                    enrollIds.Contains(x.EnrollId))
                .Select(x => new FinalizedScoreRow
                {
                    EnrollId = x.EnrollId,
                    TotalScore = x.TotalScore,
                    LetterGrade = x.LetterGrade,
                    Gpa = x.GPA
                })
                .ToListAsync();

            // Mỗi Enroll chỉ lấy một dòng điểm.
            // Nếu dữ liệu có nhiều dòng điểm chốt cho cùng Enroll,
            // cần kiểm tra lại quy tắc lưu điểm của hệ thống.
            var result = new Dictionary<int, FinalizedScoreRow>();

            foreach (var score in scores)
            {
                if (!result.ContainsKey(score.EnrollId))
                {
                    result.Add(score.EnrollId, score);
                }
            }

            return result;
        }

        // =====================================================
        // 7. XÂY DỰNG KẾT QUẢ HỌC KỲ
        // =====================================================

        private static SemesterResultViewModel BuildSemester(
            List<EligibleEnrollRow> enrolls,
            Dictionary<int, FinalizedScoreRow> scoreMap)
        {
            var first = enrolls[0];

            // Kiểm tra tất cả môn hợp lệ đã có điểm chốt chưa
            bool isCompleted = GpaCalculator.AllFinalized(
                enrolls.Select(x => x.EnrollId), scoreMap.ContainsKey);

            // Các môn đã chốt điểm
            var finalizedRows = BuildGpaRows(enrolls, scoreMap);

            int totalCredits = enrolls.Sum(x => x.Credits);

            int finalizedCredits = finalizedRows.Sum(x => x.Credits);

            var result = new SemesterResultViewModel
            {
                SessionId = first.SessionId,
                SessionName = first.SessionName,
                AcademicYear = first.AcademicYear,
                SemesterNumber = first.SemesterNumber,

                TotalCredits = totalCredits,
                FinalizedCredits = finalizedCredits,

                IsCompleted = isCompleted,

                Subjects = enrolls
                    .OrderBy(x => x.SubjectName)
                    .Select(x =>
                    {
                        bool hasScore = scoreMap.TryGetValue(
                            x.EnrollId,
                            out var score);

                        return new SubjectResultViewModel
                        {
                            SubjectId = x.SubjectId,
                            SubjectName = x.SubjectName,
                            Credits = x.Credits,

                            TotalScore = hasScore
                                ? score!.TotalScore
                                : 0,

                            LetterGrade = hasScore
                                ? score!.LetterGrade
                                : "Chưa chốt",

                            Gpa = hasScore
                                ? score!.Gpa
                                : 0,

                            IsPassed = hasScore &&
                                score!.Gpa >= PassGpa,

                            HasFinalizedScore = hasScore
                        };
                    })
                    .ToList()
            };

            // Chưa chốt đủ điểm: tuyệt đối không tính GPA học kỳ
            if (!isCompleted)
            {
                result.Average10 = 0;
                result.Gpa4 = 0;
                result.PassedCredits = 0;

                int remainingSubjects = enrolls.Count(
                    x => !scoreMap.ContainsKey(x.EnrollId));

                result.Message =
                    $"Chưa thể tính GPA học kỳ. " +
                    $"Còn {remainingSubjects} môn chưa chốt điểm.";

                return result;
            }

            // Đã đủ điểm tất cả môn: bắt đầu tính GPA
            var calculation = Calculate(finalizedRows);

            result.Average10 = calculation.Average10;
            result.Gpa4 = calculation.Gpa4;
            result.PassedCredits = calculation.PassedCredits;

            result.Message = "Đã chốt điểm tất cả môn và tính GPA thành công.";

            return result;
        }

        // =====================================================
        // 8. CHUYỂN DANH SÁCH ĐIỂM ĐÃ CHỐT THÀNH DỮ LIỆU TÍNH GPA
        // =====================================================

        private static List<GpaScoreRow> BuildGpaRows(
            List<EligibleEnrollRow> enrolls,
            Dictionary<int, FinalizedScoreRow> scoreMap)
        {
            var rows = new List<GpaScoreRow>();

            foreach (var enroll in enrolls)
            {
                if (!scoreMap.TryGetValue(enroll.EnrollId, out var score))
                    continue;

                rows.Add(new GpaScoreRow
                {
                    SessionId = enroll.SessionId,
                    SessionName = enroll.SessionName,
                    AcademicYear = enroll.AcademicYear,
                    SemesterNumber = enroll.SemesterNumber,
                    SessionStart = enroll.SessionStart,

                    SubjectId = enroll.SubjectId,
                    SubjectName = enroll.SubjectName,
                    Credits = enroll.Credits,

                    TotalScore = score.TotalScore,
                    LetterGrade = score.LetterGrade,
                    Gpa = score.Gpa
                });
            }

            return rows;
        }

        // =====================================================
        // 9. TÍNH GPA THEO TÍN CHỈ
        // =====================================================

        private static (
            double Average10,
            double Gpa4,
            int Credits,
            int PassedCredits
        ) Calculate(List<GpaScoreRow> rows)
        {
            return GpaCalculator.Calculate(rows.Select(x => (x.Credits, x.TotalScore, x.Gpa)));
        }
    }
}
