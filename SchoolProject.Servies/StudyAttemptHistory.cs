using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Utilities;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    // Cùng một quy tắc cho đăng ký và học phí. Chỉ xét kỳ bắt đầu trước kỳ cần xem.
    internal static class StudyAttemptHistory
    {
        internal sealed record PreviousResult(int SubjectId, double Gpa, double Score,
            string Grade, string Term, DateTime Start)
        {
            public bool Passed => Gpa >= 1.0;
            public bool IsMaximum => Gpa >= 4.0 || Grade == "A";
        }

        internal static Task<List<PreviousResult>> LoadAsync(
            IUnitOfWork uow, int studentId, DateTime before)
        {
            return uow.GenericRepository<StudentScore>().Query()
                .Where(s => s.IsFinalized && s.Enroll.StudentId == studentId &&
                    s.Enroll.Session!.Start < before &&
                    (s.Enroll.Status == EnrollStatus.Completed || s.Enroll.Status == EnrollStatus.Failed ||
                     s.Enroll.Status == EnrollStatus.Approved))
                .OrderBy(s => s.Enroll.Session!.Start).ThenBy(s => s.EnrollId)
                .Select(s => new PreviousResult(s.Enroll.SubjectId, s.GPA, s.TotalScore,
                    s.LetterGrade, s.Enroll.Session!.Name, s.Enroll.Session.Start))
                .ToListAsync();
        }

        internal static Dictionary<int, PreviousResult> Best(IEnumerable<PreviousResult> results)
            => GpaCalculator.BestAttempts(results, x => x.SubjectId, x => x.Gpa, x => x.Score)
                .ToDictionary(x => x.SubjectId);

        internal static StudyAttemptViewModel AttemptFor(PreviousResult? previous)
        {
            if (previous == null) return new("New");
            var grade = string.IsNullOrWhiteSpace(previous.Grade)
                ? GradeCalculator.Convert(previous.Score).LetterGrade : previous.Grade;
            return new(previous.Passed ? "Improvement" : "Retake", grade, previous.Score, previous.Term);
        }

    }
}
