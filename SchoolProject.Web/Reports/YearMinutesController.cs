using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using System.Security.Claims;

namespace SchoolProject.Web.Reports;

[ApiController, Authorize(Roles = "Admin")]
[Route("api/admin/academic-years/{id:int}/minutes")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class YearMinutesController(ApplicationDbContext db, IConfiguration configuration) : ControllerBase
{
    [HttpGet("preview")]
    public async Task<IActionResult> Preview(int id)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actor)) return Unauthorized();
        var year = await db.AcademicYears.AsNoTracking().SingleOrDefaultAsync(y => y.Id == id);
        if (year?.Status != AcademicYearStatus.Completed)
            return BadRequest(new { message = "Chỉ xem trước khi năm học đã kết thúc và chưa khóa." });
        return Ok(await new YearMinutesService(db, configuration).Preview(year, actor));
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id)
    {
        var files = await db.Database.SqlQuery<byte[]>($"""
            SELECT m.PdfData AS `Value` FROM AcademicYearMinutes m
            JOIN AcademicYears y ON y.Id = m.YearId
            WHERE m.YearId = {id} AND y.Status = {(int)AcademicYearStatus.Closed}
            """).ToListAsync();
        if (files.Count == 0) return NotFound(new { message = "Không có biên bản đã lưu cho năm này. Năm đóng trước khi cập nhật có thể chưa có PDF." });
        return Ok(new { pdf = Convert.ToBase64String(files[0]) });
    }
}
