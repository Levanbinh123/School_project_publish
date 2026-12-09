using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
namespace SchoolProject.Web.Area.Admin.Controller;
[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/majors/{majorId:int}/graduation-policy")]
public class GraduationPolicyController(IUnitOfWork uow) : ControllerBase
{
    public record GpaInput(double? MinimumGpa);
    public record SubjectInput(bool? IsRequired);
    [HttpPut("gpa")]
    public async Task<IActionResult> SetGpa(int majorId, GpaInput input)
    {
        if (input.MinimumGpa is not double gpa || !double.IsFinite(gpa) || gpa < 0 || gpa > 4) return BadRequest("GPA must be between 0 and 4.");
        var major = await uow.GenericRepository<Major>().Query(false).SingleOrDefaultAsync(x => x.Id == majorId);
        if (major == null) return NotFound();
        if (major.MinimumGraduationGpa.HasValue && major.MinimumGraduationGpa.Value != gpa &&
            await uow.GenericRepository<global::SchoolProject.Models.Student>().Query().AnyAsync(x => x.MajorId == majorId))
            return Conflict("Không thể đổi GPA đã cấu hình của ngành có sinh viên khi chưa có phiên bản chương trình đào tạo.");
        major.MinimumGraduationGpa = gpa;
        await uow.SaveAsync();
        return NoContent();
    }
    [HttpPut("subjects/{subjectId:int}")]
    public async Task<IActionResult> SetSubject(int majorId, int subjectId, SubjectInput input)
    {
        if (!input.IsRequired.HasValue) return BadRequest("Subject classification is required.");
        var subject = await uow.GenericRepository<MajorSubject>().Query(false).SingleOrDefaultAsync(x => x.MajorId == majorId && x.SubjectId == subjectId);
        if (subject == null) return NotFound();
        if (subject.IsRequired.HasValue && subject.IsRequired != input.IsRequired &&
            await uow.GenericRepository<global::SchoolProject.Models.Student>().Query().AnyAsync(x => x.MajorId == majorId))
            return Conflict("Không thể đổi phân loại môn đã cấu hình của ngành có sinh viên khi chưa có phiên bản chương trình đào tạo.");
        subject.IsRequired = input.IsRequired.Value;
        await uow.SaveAsync();
        return NoContent();
    }
}
