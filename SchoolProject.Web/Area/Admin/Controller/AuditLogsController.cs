using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController, Route("api/admin/audit-logs"), Authorize(Roles = "Admin")]
public class AuditLogsController(IUnitOfWork unitOfWork) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] int page = 1, [FromQuery] string? search = null)
    {
        if (page < 1 || page > 100000 || search?.Length > 120)
            return BadRequest(new { message = "Bộ lọc không hợp lệ." });
        const int size = 25;
        var query = unitOfWork.GenericRepository<AuditLog>().Query();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(x => x.Action.Contains(search) || x.UserId.Contains(search) ||
                (x.ActorUserName != null && x.ActorUserName.Contains(search)) ||
                (x.ActorName != null && x.ActorName.Contains(search)) || x.User.UserName!.Contains(search));
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new { x.Id, x.UserId, Actor = x.ActorUserName ?? x.User.UserName, x.ActorName, x.FeeId, x.FeeOperation, x.PaymentId, x.Action, x.CreatedAt })
            .ToListAsync();
        return Ok(new { page, size, total, items });
    }
}
