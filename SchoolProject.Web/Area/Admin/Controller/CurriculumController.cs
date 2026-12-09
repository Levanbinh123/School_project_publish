using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
namespace SchoolProject.Web.Area.Admin.Controller;
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/curricula")]
public class CurriculumController(ApplicationDbContext db) : ControllerBase
{
    public record CreateRequest(int MajorId, string Version);
    [HttpGet]
    public async Task<IActionResult> List() => Ok(await db.Set<Curriculum>().AsNoTracking().Include(x => x.Subjects).ToListAsync());
    [HttpPost]
    public async Task<IActionResult> Create(CreateRequest request)
    {
        var version = request.Version?.Trim();
        if (string.IsNullOrEmpty(version) || version.Length > 80) return BadRequest("Invalid version.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var major = await db.Majors.Include(x => x.MajorSubjects).ThenInclude(x => x.Subject).SingleOrDefaultAsync(x => x.Id == request.MajorId);
        if (major == null) return NotFound();
        if (major.MinimumGraduationGpa is not double gpa || gpa < 0 || gpa > 4 || major.RequiredCredits <= 0 || major.MajorSubjects.Any(x => x.IsRequired == null)) return Conflict("Configure graduation policy first.");
        if (await db.Set<Curriculum>().AnyAsync(x => x.MajorId == request.MajorId && x.Version == version)) return Conflict("Version already exists.");
        var curriculum = new Curriculum { MajorId = major.Id, Version = version, RequiredCredits = major.RequiredCredits, MinimumGraduationGpa = gpa, Subjects = major.MajorSubjects.Select(x => new CurriculumSubject { SubjectId = x.SubjectId, Credits = x.Subject.Credits, YearLevel = x.YearLevel, IsRequired = x.IsRequired == true }).ToList() };
        db.Add(curriculum);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(curriculum);
    }

    public record PolicyRequest(int RequiredCredits, double MinimumGraduationGpa);
    public record SubjectRequest(int YearLevel, bool IsRequired);

    [HttpPut("{id:int}/policy")]
    public async Task<IActionResult> UpdatePolicy(int id, PolicyRequest request)
    {
        if (request.RequiredCredits <= 0 || !double.IsFinite(request.MinimumGraduationGpa) || request.MinimumGraduationGpa < 0 || request.MinimumGraduationGpa > 4) return BadRequest("Invalid policy.");
        return await Change(id, c => { c.RequiredCredits = request.RequiredCredits; c.MinimumGraduationGpa = request.MinimumGraduationGpa; return null; });
    }
    [HttpPut("{id:int}/subjects/{subjectId:int}")]
    public async Task<IActionResult> SetSubject(int id, int subjectId, SubjectRequest request)
    {
        var subject = await db.Subjects.AsNoTracking().SingleOrDefaultAsync(x => x.Id == subjectId);
        if (subject == null) return NotFound();
        if (request.YearLevel <= 0 || subject.Credits <= 0) return BadRequest("Invalid subject or year level.");
        return await Change(id, c => {
            var item = c.Subjects.SingleOrDefault(x => x.SubjectId == subjectId);
            if (item == null) c.Subjects.Add(new CurriculumSubject { CurriculumId = id, SubjectId = subjectId, Credits = subject.Credits, YearLevel = request.YearLevel, IsRequired = request.IsRequired });
            else { item.YearLevel = request.YearLevel; item.IsRequired = request.IsRequired; }
            return null;
        });
    }
    [HttpDelete("{id:int}/subjects/{subjectId:int}")]
    public Task<IActionResult> RemoveSubject(int id, int subjectId) => Change(id, c => {
        var item = c.Subjects.SingleOrDefault(x => x.SubjectId == subjectId);
        if (item == null) return "Subject not in curriculum.";
        c.Subjects.Remove(item); db.Remove(item); return null;
    });
    [HttpPost("{id:int}/publish")]
    public Task<IActionResult> Publish(int id) => Change(id, c => {
        if (c.Subjects.Count == 0 || c.Subjects.Any(x => x.Credits <= 0 || x.YearLevel <= 0) || c.Subjects.Sum(x => x.Credits) < c.RequiredCredits || c.Subjects.Where(x => x.IsRequired).Sum(x => x.Credits) > c.RequiredCredits) return "Invalid curriculum credit requirements.";
        c.IsPublished = true; return null;
    });
    [HttpPost("{id:int}/archive")]
    public async Task<IActionResult> Archive(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var c = await db.Set<Curriculum>().SingleOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        if (!c.IsPublished) return Conflict("Publish first.");
        c.IsArchived = true;
        await db.SaveChangesAsync(); await tx.CommitAsync(); return NoContent();
    }
    [HttpPut("{id:int}/students/{studentId:int}")]
    public async Task<IActionResult> Assign(int id, int studentId)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var student = await db.Students.SingleOrDefaultAsync(x => x.Id == studentId && !x.IsDeleted);
        var curriculum = await db.Set<Curriculum>().SingleOrDefaultAsync(x => x.Id == id);
        if (student == null || curriculum == null) return NotFound();
        if (student.CurriculumId == id) return NoContent();
        if (student.CurriculumId != null || student.Status == StudentStatus.Graduated || student.Status == StudentStatus.DroppedOut) return Conflict("Student curriculum cannot be reassigned.");
        if (!curriculum.IsPublished || curriculum.IsArchived || curriculum.MajorId != student.MajorId) return Conflict("Curriculum is not available for this major.");
        if (await db.Set<Enroll>().AnyAsync(x => x.StudentId == studentId)) return Conflict("Students with enrollment history require a separate migration review.");
        student.CurriculumId = id;
        await db.SaveChangesAsync(); await tx.CommitAsync(); return NoContent();
    }
    private async Task<IActionResult> Change(int id, Func<Curriculum, string?> change)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var c = await db.Set<Curriculum>().Include(x => x.Subjects).SingleOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        if (c.IsPublished || c.IsArchived) return Conflict("Published or archived curriculum is immutable.");
        var error = change(c);
        if (error != null) return BadRequest(error);
        await db.SaveChangesAsync(); await tx.CommitAsync(); return Ok(c);
    }
}
