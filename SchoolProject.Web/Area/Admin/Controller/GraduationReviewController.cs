using System.Security.Claims;
using System.Text.Json;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/students/{studentId:int}/graduation-review")]
public class GraduationReviewController(IUnitOfWork unitOfWork, IGpaService gpaService) : ControllerBase
{
    // Review and approval share the same eligibility calculation.
    [HttpGet]
    public async Task<IActionResult> Review(int studentId)
    {
        var result = await Evaluate(studentId);
        return result == null ? NotFound() : Ok(result);
    }

    private async Task<object?> Evaluate(int studentId)
    {
        var student = await unitOfWork.GenericRepository<global::SchoolProject.Models.Student>().Query()
            .Where(s => s.Id == studentId && !s.IsDeleted)
            .Select(s => new { s.Id, s.MajorId, s.CurriculumId, s.Status, s.Major.RequiredCredits, s.Major.MinimumGraduationGpa })
            .SingleOrDefaultAsync();
        if (student == null) return null;
        var transcript = await gpaService.GetTranscript(studentId);
        var version = student.CurriculumId.HasValue
            ? await unitOfWork.GenericRepository<Curriculum>().Query()
                .SingleOrDefaultAsync(c => c.Id == student.CurriculumId.Value && c.MajorId == student.MajorId && c.IsPublished)
            : null;
        var validVersion = !student.CurriculumId.HasValue || version != null;
        var requiredCredits = version?.RequiredCredits ?? student.RequiredCredits;
        var minimumGpa = version?.MinimumGraduationGpa ?? student.MinimumGraduationGpa;
        var curriculum = version != null
            ? await (from x in unitOfWork.GenericRepository<CurriculumSubject>().Query()
                     join subject in unitOfWork.GenericRepository<Subject>().Query() on x.SubjectId equals subject.Id
                     where x.CurriculumId == version.Id
                     select new { x.SubjectId, subject.Name, x.Credits, IsRequired = (bool?)x.IsRequired }).ToListAsync()
            : await unitOfWork.GenericRepository<MajorSubject>().Query()
                .Where(x => x.MajorId == student.MajorId)
                .Select(x => new { x.SubjectId, x.Subject.Name, x.Subject.Credits, x.IsRequired }).ToListAsync();
        var passed = transcript.Semesters.Where(s => s.IsCompleted)
            .SelectMany(s => s.Subjects).Where(s => s.HasFinalizedScore && s.IsPassed)
            .Select(s => s.SubjectId).ToHashSet();
        var curriculumPassedCredits = curriculum.Where(x => passed.Contains(x.SubjectId)).Sum(x => x.Credits);
        var curriculumTotalCredits = curriculum.Sum(x => x.Credits);
        var missing = curriculum.Where(x => !passed.Contains(x.SubjectId)).ToList();
        var outstanding = await unitOfWork.GenericRepository<Fee>().Query()
            .Where(f => f.StudentId == studentId && f.Status != "Paid" && f.Status != "Cancelled")
            .CountAsync();
        var pending = await unitOfWork.GenericRepository<Enroll>().Query()
            .AnyAsync(e => e.StudentId == studentId && (e.Status == EnrollStatus.Registered || e.Status == EnrollStatus.Approved));
        var openSessions = await unitOfWork.GenericRepository<Enroll>().Query()
            .Where(e => e.StudentId == studentId && (e.Status == EnrollStatus.Completed || e.Status == EnrollStatus.Failed))
            .Select(e => e.SessionId).Distinct().ToListAsync();
        var hasOpenSessions = await unitOfWork.GenericRepository<Session>().Query()
            .AnyAsync(s => openSessions.Contains(s.Id) && s.Status != SessionStatus.Completed);
        var eligible = validVersion && student.Status == StudentStatus.Studying && requiredCredits > 0
            && transcript.CumulativePassedCredits >= requiredCredits
            && curriculumPassedCredits >= requiredCredits
            && minimumGpa.HasValue && transcript.CumulativeGpa4 >= minimumGpa.Value
            && curriculum.Count > 0 && curriculum.All(x => x.IsRequired.HasValue)
            && !missing.Any(x => x.IsRequired == true) && outstanding == 0 && !pending
            && !hasOpenSessions && !transcript.Semesters.Any(s => !s.IsCompleted);
        return new {
            studentId, student.MajorId, student.Status, RequiredCredits = requiredCredits, student.CurriculumId, curriculumVersion = version?.Version, validVersion,
            transcript.CumulativePassedCredits, transcript.CumulativeGpa4,
            hasRequiredCredits = requiredCredits > 0 && transcript.CumulativePassedCredits >= requiredCredits,
            outstandingFeeCount = outstanding,
            hasPendingEnrollments = pending,
            hasIncompleteResults = transcript.Semesters.Any(s => !s.IsCompleted),
            curriculumSubjectCount = curriculum.Count,
            curriculumPassedCredits,
            curriculumTotalCredits,
            hasEnoughCurriculumCredits = requiredCredits > 0 && curriculumPassedCredits >= requiredCredits,
            curriculumCanMeetRequiredCredits = requiredCredits > 0 && curriculumTotalCredits >= requiredCredits,
            unpassedCurriculumSubjects = missing,
            MinimumGraduationGpa = minimumGpa,
            policyConfigured = validVersion && minimumGpa.HasValue && curriculum.Count > 0 && curriculum.All(x => x.IsRequired.HasValue),
            meetsMinimumGpa = minimumGpa.HasValue && transcript.CumulativeGpa4 >= minimumGpa.Value,
            missingRequiredSubjects = missing.Where(x => x.IsRequired == true),
            eligible, hasOpenSessions,
            requiresManualReview = true,
            message = "Preliminary review only. Verify policyConfigured and all academic and financial conditions."
        };
    }

    public sealed class ApprovalInput
    {
        [Required, StringLength(1000)] public string Reason { get; set; } = "";
    }

    [HttpPost("approve")]
    public async Task<IActionResult> Approve(int studentId, ApprovalInput input)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (string.IsNullOrWhiteSpace(input.Reason)) return BadRequest("Reason is required.");
        await using var tx = await unitOfWork.BeginTransactionAsync();
        await unitOfWork.LockStudentAsync(studentId);
        var student = await unitOfWork.GenericRepository<global::SchoolProject.Models.Student>().Query(false)
            .SingleOrDefaultAsync(s => s.Id == studentId && !s.IsDeleted);
        if (student == null) return NotFound();
        if (student.Status != StudentStatus.Studying) return Conflict("Student is not studying.");
        var result = await Evaluate(studentId);
        if (result == null) return NotFound();
        var snapshot = JsonSerializer.SerializeToElement(result);
        if (!snapshot.GetProperty("eligible").GetBoolean()) return Conflict(result);
        if (await unitOfWork.GenericRepository<GraduationRecord>().Query().AnyAsync(r => r.StudentId == studentId))
            return Conflict("Graduation record already exists.");
        unitOfWork.GenericRepository<GraduationRecord>().Add(new GraduationRecord {
            StudentId = studentId, MajorId = snapshot.GetProperty("MajorId").GetInt32(),
            RequiredCredits = snapshot.GetProperty("RequiredCredits").GetInt32(),
            PassedCredits = snapshot.GetProperty("CumulativePassedCredits").GetInt32(),
            CurriculumPassedCredits = snapshot.GetProperty("curriculumPassedCredits").GetInt32(),
            Gpa = snapshot.GetProperty("CumulativeGpa4").GetDouble(),
            MinimumGpa = snapshot.GetProperty("MinimumGraduationGpa").GetDouble(),
            ApprovedAt = DateTime.UtcNow, ApprovedBy = userId, Reason = input.Reason.Trim(),
            ReviewJson = snapshot.GetRawText()
        });
        student.Status = StudentStatus.Graduated;
        student.StatusReason = "Graduation approved";
        unitOfWork.GenericRepository<AuditLog>().Add(new AuditLog {
            UserId = userId, CreatedAt = DateTime.UtcNow,
            Action = "GraduationApproved:" + JsonSerializer.Serialize(new { studentId, reason = input.Reason.Trim(), review = snapshot })
        });
        await unitOfWork.SaveAsync();
        await tx.CommitAsync();
        return Ok(new { studentId, status = student.Status, review = snapshot });
    }
}
