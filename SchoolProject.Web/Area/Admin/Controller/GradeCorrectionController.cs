using SchoolProject.Utilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
namespace SchoolProject.Web.Area.Admin.Controller;
[ApiController]
[Route("api/grade-corrections")]
public class GradeCorrectionController(IUnitOfWork uow) : ControllerBase
{
    public sealed class Proposal
    {
        [Required, StringLength(1000)] public string Reason { get; set; } = "";
        [Required] public double? Attendance { get; set; }
        [Required] public double? Quiz { get; set; }
        [Required] public double? Midterm { get; set; }
        [Required] public double? Final { get; set; }
    }
    [Authorize(Roles = "Teacher")]
    [HttpPost("class/{classId:int}/score/{scoreId:int}")]
    public async Task<IActionResult> Submit(int classId, int scoreId, Proposal p)
    {
        var values = new[] { p.Attendance, p.Quiz, p.Midterm, p.Final };
        if (string.IsNullOrWhiteSpace(p.Reason) || values.Any(x => !x.HasValue || !double.IsFinite(x.Value) || x.Value < 0 || x.Value > 10)) return BadRequest();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await using var tx = await uow.BeginTransactionAsync();
        await uow.LockClassSessionAsync(classId);
        var user = await uow.GenericRepository<ApplicationUser>().Query().SingleOrDefaultAsync(x => x.Id == userId);
        var cls = await uow.GenericRepository<ClassSession>().Query().SingleOrDefaultAsync(x => x.Id == classId);
        if (user?.TeacherId == null || cls == null || cls.HomeroomTeacherId != user.TeacherId) return Forbid();
        var score = await uow.GenericRepository<StudentScore>().Query().Include(x => x.Enroll).SingleOrDefaultAsync(x => x.Id == scoreId && x.Enroll.ClassSessionId == classId);
        if (score == null) return NotFound();
        if (!score.IsFinalized || cls.Status == ClassSessionStatus.Cancelled || !await IsSessionOpen(cls.SessionId)) return Conflict();
        var repo = uow.GenericRepository<GradeCorrectionRequest>();
        if (await repo.ExistsAsync(x => x.StudentScoreId == scoreId && x.Status == "Pending")) return Conflict();
        var request = new GradeCorrectionRequest { StudentScoreId = scoreId, ClassSessionId = classId, RequestedBy = userId!, Reason = p.Reason.Trim(), OldTotal = score.TotalScore, OldAttendance = score.AttendanceScore, OldQuiz = score.QuizScore, OldMidterm = score.MidtermScore, OldFinal = score.FinalScore, ProposedAttendance = p.Attendance!.Value, ProposedQuiz = p.Quiz!.Value, ProposedMidterm = p.Midterm!.Value, ProposedFinal = p.Final!.Value };
        repo.Add(request);
        await uow.SaveAsync();
        await tx.CommitAsync();
        return Ok(request);
    }
    [Authorize(Roles = "Admin")]
    [HttpGet("pending")]
    public async Task<IActionResult> Pending() => Ok(await DescribeRequests(
        uow.GenericRepository<GradeCorrectionRequest>().Query()
            .Where(x => x.Status == "Pending").OrderBy(x => x.Id).Take(100)));

    [Authorize(Roles = "Admin,Teacher")]
    [HttpGet("history")]
    public async Task<IActionResult> History(int page = 1, int pageSize = 30)
    {
        if (page < 1 || page > 100000 || pageSize < 1 || pageSize > 100) return BadRequest();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var query = uow.GenericRepository<GradeCorrectionRequest>().Query();
        if (!User.IsInRole("Admin")) query = query.Where(x => x.RequestedBy == userId);
        return Ok(await DescribeRequests(query.OrderByDescending(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)));
    }

    // Enrich only the already-authorized request page. Missing/deleted
    // related records do not hide the historical request.
    private async Task<object> DescribeRequests(IQueryable<GradeCorrectionRequest> query)
    {
        var requests = await query.ToListAsync();
        if (requests.Count == 0) return Array.Empty<object>();
        var scoreIds = requests.Select(x => x.StudentScoreId).Distinct().ToArray();
        var classIds = requests.Select(x => x.ClassSessionId).Distinct().ToArray();
        var requesterIds = requests.Select(x => x.RequestedBy).Distinct().ToArray();

        var scores = await uow.GenericRepository<StudentScore>().Query()
            .Where(x => scoreIds.Contains(x.Id))
            .Select(x => new {
                x.Id,
                x.Enroll.StudentId,
                StudentName = x.Enroll.Student == null ? null :
                    x.Enroll.Student.FirstName + " " + x.Enroll.Student.LastName
            }).ToDictionaryAsync(x => x.Id);
        var classes = await uow.GenericRepository<ClassSession>().Query()
            .Where(x => classIds.Contains(x.Id))
            .Select(x => new {
                x.Id,
                ClassName = x.Class.Name,
                SubjectName = x.Subject == null ? null : x.Subject.Name
            }).ToDictionaryAsync(x => x.Id);
        var requesters = await uow.GenericRepository<ApplicationUser>().Query()
            .Where(x => requesterIds.Contains(x.Id))
            .Select(x => new { x.Id, x.FullName })
            .ToDictionaryAsync(x => x.Id);

        return requests.Select(r => {
            scores.TryGetValue(r.StudentScoreId, out var score);
            classes.TryGetValue(r.ClassSessionId, out var cls);
            requesters.TryGetValue(r.RequestedBy, out var requester);
            return new
            {
                r.Id,
                r.StudentScoreId,
                r.ClassSessionId,
                r.RequestedBy,
                r.Reason,
                r.OldTotal,
                r.OldAttendance,
                r.OldQuiz,
                r.OldMidterm,
                r.OldFinal,
                r.ProposedAttendance,
                r.ProposedQuiz,
                r.ProposedMidterm,
                r.ProposedFinal,
                r.ReviewedBy,
                r.ReviewReason,
                r.ReviewedAt,
                r.ApprovedTotal,
                r.Status,
                r.CreatedAt,
                StudentId = score?.StudentId,
                StudentName = score?.StudentName,
                ClassName = cls?.ClassName,
                SubjectName = cls?.SubjectName,
                RequesterName = requester?.FullName
            };
        }).ToArray();
    }

    public sealed class Decision
    {
        [Required, StringLength(1000)] public string Reason { get; set; } = "";
    }
    private async Task<bool> IsSessionOpen(int sessionId) => await uow.GenericRepository<Session>().Query().AnyAsync(x => x.Id == sessionId && x.Status == SessionStatus.Active && !x.IsAcademicYearClosed && (x.AcademicYearInfo == null || x.AcademicYearInfo.Status != AcademicYearStatus.Closed));

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/approve")]
    public Task<IActionResult> Approve(int id, Decision decision) => Review(id, decision, true);
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:int}/reject")]
    public Task<IActionResult> Reject(int id, Decision decision) => Review(id, decision, false);

    private async Task<IActionResult> Review(int id, Decision decision, bool approve)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(decision.Reason)) return BadRequest();
        var repo = uow.GenericRepository<GradeCorrectionRequest>();
        var initial = await repo.Query().SingleOrDefaultAsync(x => x.Id == id);
        if (initial == null) return NotFound();
        await using var tx = await uow.BeginTransactionAsync();
        await uow.LockClassSessionAsync(initial.ClassSessionId);
        var request = await repo.Query(false).SingleOrDefaultAsync(x => x.Id == id);
        if (request == null) return NotFound();
        if (request.Status != "Pending") return Conflict("Request already reviewed.");
        if (approve)
        {
            var cls = await uow.GenericRepository<ClassSession>().Query().SingleOrDefaultAsync(x => x.Id == request.ClassSessionId);
            if (cls == null || cls.Status == ClassSessionStatus.Cancelled || !await IsSessionOpen(cls.SessionId)) return Conflict("Academic data is locked.");
            var score = await uow.GenericRepository<StudentScore>().Query(false).Include(x => x.Enroll).SingleOrDefaultAsync(x => x.Id == request.StudentScoreId && x.Enroll.ClassSessionId == cls.Id);
            if (score == null || !score.IsFinalized || (score.Enroll.Status != EnrollStatus.Completed && score.Enroll.Status != EnrollStatus.Failed)) return Conflict();
            if (score.TotalScore != request.OldTotal || score.AttendanceScore != request.OldAttendance || score.QuizScore != request.OldQuiz || score.MidtermScore != request.OldMidterm || score.FinalScore != request.OldFinal) return Conflict("Original scores have changed.");
            var config = await uow.GenericRepository<GradeConfiguration>().Query().SingleOrDefaultAsync(x => x.ClassSessionId == cls.Id);
            if (config == null) return Conflict("Missing grade configuration.");
            var weights = new[] { config.AttendanceWeight, config.QuizWeight, config.MidtermWeight, config.FinalWeight };
            var values = new[] { request.ProposedAttendance, request.ProposedQuiz, request.ProposedMidterm, request.ProposedFinal };
            if (weights.Any(x => x < 0 || x > 100) || weights.Sum() != 100 || (!cls.HasAttendance && weights[0] != 0) || values.Any(x => !double.IsFinite(x) || x < 0 || x > 10)) return Conflict("Invalid grade configuration or proposal.");
            var total = GradeCalculator.Total(values[0], values[1], values[2], values[3], weights[0], weights[1], weights[2], weights[3]);
            score.AttendanceScore = values[0]; score.QuizScore = values[1]; score.MidtermScore = values[2]; score.FinalScore = values[3];
            score.TotalScore = total;
            (score.LetterGrade, score.GPA) = GradeCalculator.Convert(total);
            score.Enroll.Status = total >= 4 ? EnrollStatus.Completed : EnrollStatus.Failed;
            request.ApprovedTotal = total;
        }
        request.Status = approve ? "Approved" : "Rejected";
        request.ReviewedBy = userId;
        request.ReviewReason = decision.Reason.Trim();
        request.ReviewedAt = DateTime.UtcNow;
        uow.GenericRepository<AuditLog>().Add(new AuditLog { UserId = userId, Action = $"GradeCorrection:{id}:{request.Status}", CreatedAt = DateTime.UtcNow });
        await uow.SaveAsync();
        await tx.CommitAsync();
        return Ok(request);
    }
}
