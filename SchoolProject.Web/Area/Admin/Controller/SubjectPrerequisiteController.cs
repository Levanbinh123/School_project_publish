using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
namespace SchoolProject.Web.Area.Admin.Controller;
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/subjects/{subjectId:int}/prerequisites")]
public class SubjectPrerequisiteController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(int subjectId) => Ok(await db.Set<SubjectPrerequisite>().AsNoTracking().Where(x => x.SubjectId == subjectId).ToListAsync());

    [HttpPut("{requiredId:int}")]
    public async Task<IActionResult> Add(int subjectId, int requiredId)
    {
        if (subjectId == requiredId) return BadRequest("A subject cannot require itself.");
        await using var tx = await db.Database.BeginTransactionAsync(
     System.Data.IsolationLevel.ReadCommitted);
        if (await db.Subjects.CountAsync(x => x.Id == subjectId || x.Id == requiredId) != 2) return NotFound();
        var edges = await db.Set<SubjectPrerequisite>().ToListAsync();
        if (edges.Any(x => x.SubjectId == subjectId && x.RequiredSubjectId == requiredId)) return NoContent();
        if (await db.Set<Enroll>().AnyAsync(x => x.SubjectId == subjectId)) return Conflict("Subject already has enrollment history; curriculum versioning is required.");
        var graph = edges.ToLookup(x => x.SubjectId, x => x.RequiredSubjectId);
        var visited = new HashSet<int>();
        var pending = new Stack<int>();
        pending.Push(requiredId);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current == subjectId) return Conflict("Circular prerequisite.");
            if (!visited.Add(current)) continue;
            foreach (var next in graph[current]) pending.Push(next);
        }
        db.Add(new SubjectPrerequisite { SubjectId = subjectId, RequiredSubjectId = requiredId });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }
    [HttpDelete("{requiredId:int}")]
    public async Task<IActionResult> Remove(int subjectId, int requiredId)
    {
        await using var tx = await db.Database.BeginTransactionAsync(
    System.Data.IsolationLevel.ReadCommitted);
        var edge = await db.Set<SubjectPrerequisite>().FindAsync(subjectId, requiredId);
        if (edge == null) return NoContent();
        if (await db.Set<Enroll>().AnyAsync(x => x.SubjectId == subjectId)) return Conflict("Subject already has enrollment history.");
        db.Remove(edge);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }
}
