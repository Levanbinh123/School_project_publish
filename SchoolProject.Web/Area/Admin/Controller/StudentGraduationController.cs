using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController]
[Authorize(Roles = "Student")]
[Route("api/student/graduation")]
public class StudentGraduationController(IUnitOfWork unitOfWork, IGpaService gpaService) : ControllerBase
{
    private sealed record Course(int SubjectId, string Name, int Credits, int YearLevel, bool? IsRequired);

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var student = await unitOfWork.GenericRepository<global::SchoolProject.Models.Student>().Query()
            .Where(s => s.KeyId == userId && !s.IsDeleted)
            .Select(s => new
            {
                s.Id, s.FirstName, s.LastName, s.Status, s.CurriculumId, s.MajorId,
                MajorName = s.Major.Name, s.Major.RequiredCredits, s.Major.MinimumGraduationGpa
            })
            .SingleOrDefaultAsync();
        if (student == null) return NotFound();

        var version = student.CurriculumId.HasValue
            ? await unitOfWork.GenericRepository<Curriculum>().Query()
                .Where(c => c.Id == student.CurriculumId && c.MajorId == student.MajorId && c.IsPublished)
                .Select(c => new { c.Id, c.Version, c.RequiredCredits, c.MinimumGraduationGpa })
                .SingleOrDefaultAsync()
            : null;
        var record = await unitOfWork.GenericRepository<GraduationRecord>().Query()
            .Where(r => r.StudentId == student.Id)
            .Select(r => new { r.RequiredCredits, r.PassedCredits, r.CurriculumPassedCredits, r.Gpa, r.MinimumGpa, r.ApprovedAt })
            .SingleOrDefaultAsync();

        // Chỉ sinh viên chưa được gán phiên bản mới dùng danh mục chung của ngành.
        var validVersion = !student.CurriculumId.HasValue || version != null;
        var courses = new List<Course>();
        if (version != null)
        {
            courses = await (from row in unitOfWork.GenericRepository<CurriculumSubject>().Query()
                             join subject in unitOfWork.GenericRepository<Subject>().Query()
                                 on row.SubjectId equals subject.Id
                             where row.CurriculumId == version.Id
                             select new Course(row.SubjectId, subject.Name, row.Credits, row.YearLevel, row.IsRequired))
                            .ToListAsync();
        }
        else if (!student.CurriculumId.HasValue)
        {
            courses = await unitOfWork.GenericRepository<MajorSubject>().Query()
                .Where(m => m.MajorId == student.MajorId)
                .Select(m => new Course(m.SubjectId, m.Subject.Name, m.Subject.Credits, m.YearLevel, m.IsRequired))
                .ToListAsync();
        }

        var ids = courses.Select(c => c.SubjectId).ToArray();
        var prerequisites = new Dictionary<int, string[]>();
        if (ids.Length > 0)
        {
            var links = await (from link in unitOfWork.GenericRepository<SubjectPrerequisite>().Query()
                               join subject in unitOfWork.GenericRepository<Subject>().Query()
                                   on link.RequiredSubjectId equals subject.Id
                               where ids.Contains(link.SubjectId)
                               select new { link.SubjectId, subject.Name }).ToListAsync();
            prerequisites = links.GroupBy(x => x.SubjectId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Name).OrderBy(n => n).ToArray());
        }

        // Dùng đúng lượt đã được bảng điểm toàn khóa chọn, kể cả sau khi cải thiện.
        var transcript = await gpaService.GetTranscript(student.Id);
        var counted = transcript.Semesters.Where(t => t.IsCompleted)
            .SelectMany(t => t.Subjects.Where(s => s.HasFinalizedScore && s.CountsTowardCumulative == true)
                .Select(s => new { Subject = s, t.SessionName, t.AcademicYear }))
            .GroupBy(x => x.Subject.SubjectId).ToDictionary(g => g.Key, g => g.First());
        var pending = transcript.Semesters.Where(t => !t.IsCompleted)
            .SelectMany(t => t.Subjects.Select(s => new { s.SubjectId, s.HasFinalizedScore, t.SessionName, t.AcademicYear }))
            .GroupBy(s => s.SubjectId).ToDictionary(g => g.Key, g => g.Last());
        var registered = (await unitOfWork.GenericRepository<Enroll>().Query()
            .Where(e => e.StudentId == student.Id && e.Status == EnrollStatus.Registered)
            .OrderBy(e => e.Session!.Start)
            .Select(e => new { e.SubjectId, e.Session!.Name }).ToListAsync())
            .GroupBy(e => e.SubjectId).ToDictionary(g => g.Key, g => g.Last().Name);

        var subjects = courses.OrderBy(c => c.YearLevel).ThenBy(c => c.Name).Select(c =>
        {
            counted.TryGetValue(c.SubjectId, out var result);
            var score = result?.Subject;
            pending.TryGetValue(c.SubjectId, out var open);
            registered.TryGetValue(c.SubjectId, out var registrationTerm);
            var inProgress = open != null
                ? (open.HasFinalizedScore ? "AwaitingSemester" : "InProgress")
                : registrationTerm != null ? "Registered" : null;
            return new
            {
                c.SubjectId, c.Name, c.Credits, c.YearLevel, c.IsRequired,
                prerequisites = prerequisites.GetValueOrDefault(c.SubjectId, Array.Empty<string>()),
                isPassed = score?.IsPassed == true,
                resultStatus = score == null ? inProgress ?? "NotTaken" : score.IsPassed ? "Passed" : "Failed",
                pendingStatus = score == null ? null : inProgress,
                totalScore = score?.TotalScore, letterGrade = score?.LetterGrade,
                sessionName = result?.SessionName ?? open?.SessionName ?? registrationTerm,
                academicYear = result?.AcademicYear ?? open?.AcademicYear
            };
        }).ToList();

        var target = version?.RequiredCredits ?? student.RequiredCredits;
        var earned = subjects.Where(s => s.isPassed).Sum(s => s.Credits);
        var hasPlan = validVersion && subjects.Count > 0;
        var missing = Math.Max(0, target - Math.Min(transcript.CumulativePassedCredits, earned));
        return Ok(new
        {
            studentId = student.Id, fullName = (student.LastName + " " + student.FirstName).Trim(),
            status = student.Status.ToString(), isGraduated = student.Status == StudentStatus.Graduated,
            student.MajorName, student.CurriculumId, curriculumVersion = version?.Version, validVersion,
            // Bảo toàn các trường cũ và số liệu đã phê duyệt. Phần progress phản ánh hiện tại.
            requiredCredits = record?.RequiredCredits ?? target, record,
            progress = new
            {
                transcript.CumulativePassedCredits,
                cumulativeGpa4 = transcript.CumulativeCredits > 0 ? (double?)transcript.CumulativeGpa4 : null,
                requiredCredits = validVersion && target > 0 ? (int?)target : null,
                minimumGpa = validVersion ? version?.MinimumGraduationGpa ?? student.MinimumGraduationGpa : null,
                curriculumPassedCredits = hasPlan ? (int?)earned : null,
                remainingCredits = hasPlan && target > 0 ? (int?)missing : null,
                missingRequiredCount = hasPlan ? (int?)subjects.Count(s => s.IsRequired == true && !s.isPassed) : null,
                hasIncompleteResults = pending.Count > 0
            },
            subjects
        });
    }
}
