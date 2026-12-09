using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController]
[Authorize(Roles = "Student")]
[Route("api/student/graduation")]
public class StudentGraduationController(IUnitOfWork unitOfWork) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var student = await unitOfWork.GenericRepository<global::SchoolProject.Models.Student>().Query()
            .Where(s => s.KeyId == userId && !s.IsDeleted)
            .Select(s => new { s.Id, s.FirstName, s.LastName, s.Status, s.CurriculumId, s.MajorId, s.Major.RequiredCredits })
            .SingleOrDefaultAsync();
        if (student == null) return NotFound();
        var version = await unitOfWork.GenericRepository<Curriculum>().Query()
            .Where(c => c.Id == student.CurriculumId && c.MajorId == student.MajorId && c.IsPublished)
            .Select(c => new { c.Version, c.RequiredCredits }).SingleOrDefaultAsync();
        var record = await unitOfWork.GenericRepository<GraduationRecord>().Query()
            .Where(r => r.StudentId == student.Id)
            .Select(r => new { r.RequiredCredits, r.PassedCredits, r.CurriculumPassedCredits, r.Gpa, r.MinimumGpa, r.ApprovedAt })
            .SingleOrDefaultAsync();
        return Ok(new { studentId = student.Id, fullName = student.LastName + " " + student.FirstName,
            status = student.Status.ToString(), isGraduated = student.Status == StudentStatus.Graduated,
            requiredCredits = record?.RequiredCredits ?? version?.RequiredCredits ?? student.RequiredCredits, student.CurriculumId, curriculumVersion = version?.Version, record });
    }
}
