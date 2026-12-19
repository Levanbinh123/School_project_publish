using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController, Route("api/admin/organization"), Authorize(Roles = "Admin")]
public class OrganizationController(ApplicationDbContext db, IAuditService audit) : ControllerBase
{
    public record CatalogInput([Required, StringLength(150)] string Name, int? FacultyId);
    public record AssignmentInput(int? UnitId);

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        return Ok(new {
            faculties = await db.Faculties.AsNoTracking().OrderBy(x => x.Name).ToListAsync(),
            departments = await db.Departments.AsNoTracking().OrderBy(x => x.Name).ToListAsync(),
            majors = await db.Majors.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name, x.FacultyId }).ToListAsync(),
            teachers = await db.Teachers.AsNoTracking().OrderBy(x => x.LastName)
                .Select(x => new { x.Id, Name = x.FirstName + " " + x.LastName, x.DepartmentId }).ToListAsync()
        });
    }

    [HttpPost("faculties")]
    public Task<IActionResult> AddFaculty(CatalogInput input) => SaveFaculty(null, input);
    [HttpPut("faculties/{id:int}")]
    public Task<IActionResult> EditFaculty(int id, CatalogInput input) => SaveFaculty(id, input);

    private async Task<IActionResult> SaveFaculty(int? id, CatalogInput input)
    {
        var name = input.Name.Trim();
        if (name.Length == 0) return BadRequest(new { message = "Tên khoa không được để trống." });
        if (await db.Faculties.AnyAsync(x => x.Name == name && x.Id != id))
            return Conflict(new { message = "Tên khoa đã tồn tại." });
        var entity = id.HasValue ? await db.Faculties.FindAsync(id.Value) : new Faculty();
        if (entity == null) return NotFound();
        entity.Name = name;
        if (!id.HasValue) db.Faculties.Add(entity);
        return await Save($"Lưu khoa: {name}; id={id}");
    }

    [HttpPost("departments")]
    public Task<IActionResult> AddDepartment(CatalogInput input) => SaveDepartment(null, input);
    [HttpPut("departments/{id:int}")]
    public Task<IActionResult> EditDepartment(int id, CatalogInput input) => SaveDepartment(id, input);

    private async Task<IActionResult> SaveDepartment(int? id, CatalogInput input)
    {
        var name = input.Name.Trim();
        if (name.Length == 0 || !input.FacultyId.HasValue ||
            !await db.Faculties.AnyAsync(x => x.Id == input.FacultyId))
            return BadRequest(new { message = "Nhập tên bộ môn và chọn khoa hợp lệ." });
        if (await db.Departments.AnyAsync(x => x.Name == name && x.FacultyId == input.FacultyId && x.Id != id))
            return Conflict(new { message = "Tên bộ môn đã tồn tại trong khoa." });
        var entity = id.HasValue ? await db.Departments.FindAsync(id.Value) : new Department();
        if (entity == null) return NotFound();
        entity.Name = name;
        entity.FacultyId = input.FacultyId.Value;
        if (!id.HasValue) db.Departments.Add(entity);
        return await Save($"Lưu bộ môn: {name}; id={id}; khoa={input.FacultyId}");
    }

    [HttpDelete("faculties/{id:int}")]
    public async Task<IActionResult> DeleteFaculty(int id)
    {
        var entity = await db.Faculties.FindAsync(id);
        if (entity == null) return NotFound();
        if (await db.Departments.AnyAsync(x => x.FacultyId == id) || await db.Majors.AnyAsync(x => x.FacultyId == id))
            return Conflict(new { message = "Khoa còn ngành hoặc bộ môn. Hãy chuyển hoặc gỡ liên kết trước." });
        db.Faculties.Remove(entity);
        return await Save($"Xóa khoa: {id}");
    }

    [HttpDelete("departments/{id:int}")]
    public async Task<IActionResult> DeleteDepartment(int id)
    {
        var entity = await db.Departments.FindAsync(id);
        if (entity == null) return NotFound();
        if (await db.Teachers.AnyAsync(x => x.DepartmentId == id))
            return Conflict(new { message = "Bộ môn còn giảng viên. Hãy gỡ liên kết trước." });
        db.Departments.Remove(entity);
        return await Save($"Xóa bộ môn: {id}");
    }

    [HttpPut("majors/{id:int}")]
    public async Task<IActionResult> AssignMajor(int id, AssignmentInput input)
    {
        var entity = await db.Majors.FindAsync(id);
        if (entity == null) return NotFound();
        if (input.UnitId.HasValue && !await db.Faculties.AnyAsync(x => x.Id == input.UnitId))
            return BadRequest(new { message = "Khoa không tồn tại." });
        entity.FacultyId = input.UnitId;
        return await Save($"Gán khoa cho ngành: {id}; khoa={input.UnitId}");
    }

    [HttpPut("teachers/{id:int}")]
    public async Task<IActionResult> AssignTeacher(int id, AssignmentInput input)
    {
        var entity = await db.Teachers.FindAsync(id);
        if (entity == null) return NotFound();
        if (input.UnitId.HasValue && !await db.Departments.AnyAsync(x => x.Id == input.UnitId))
            return BadRequest(new { message = "Bộ môn không tồn tại." });
        entity.DepartmentId = input.UnitId;
        return await Save($"Gán bộ môn cho giảng viên: {id}; bộ môn={input.UnitId}");
    }

    private async Task<IActionResult> Save(string action)
    {
        audit.Record(action);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Conflict(new { message = "Dữ liệu trùng hoặc còn liên kết. Tải lại danh mục và thử lại." }); }
        return Ok(new { message = "Đã lưu." });
    }
}
