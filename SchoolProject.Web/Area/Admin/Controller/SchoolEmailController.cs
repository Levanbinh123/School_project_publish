using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;
using SchoolProject.Web.Services;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/school-email")]
public sealed class SchoolEmailController(ApplicationDbContext db, IAuditService audit, SchoolEmailDelivery delivery)
    : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(int? classSessionId, int? feeId, string? eventType, int page = 1)
    {
        if (page is < 1 or > 100000 || (eventType != null &&
            eventType is not (SchoolEmailQueue.ClassCancelled or SchoolEmailQueue.RefundConfirmed)))
            return BadRequest(new { message = "Bộ lọc không hợp lệ." });

        var query = db.SchoolEmailNotifications.AsNoTracking().AsQueryable();
        if (classSessionId is int classId) query = query.Where(x => x.ClassSessionId == classId);
        if (feeId is int f) query = query.Where(x => x.FeeId == f);
        if (eventType != null) query = query.Where(x => x.EventType == eventType);
        var counts = await query.GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        const int pageSize = 50;
        var rows = await query.OrderByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.Id, x.EventType, x.RecipientKind, x.RecipientId, x.RecipientName, x.RecipientEmail,
                x.Subject, x.Status, x.Attempts, x.Error, x.CreatedAtUtc, x.LastAttemptAtUtc,
                x.SentAtUtc, x.ProviderId, x.FeeId, x.ClassSessionId
            }).ToListAsync();

        var cancellation = classSessionId.HasValue
            ? await db.ClassSessions.AsNoTracking().Where(x => x.Id == classSessionId.Value)
                .Select(x => new { x.CancellationReason, x.CancelledAtUtc, x.CancelledByName }).SingleOrDefaultAsync()
            : null;
        return Ok(new { configured = delivery.IsConfigured, counts, rows, cancellation, page,
            pageSize, total = counts.Sum(x => x.Count) });
    }

    [HttpPost("{id}/retry")]
    public async Task<IActionResult> Retry(string id)
    {
        if (!delivery.IsConfigured)
            return Conflict(new { message = "Chưa cấu hình dịch vụ gửi email." });

        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
        var row = await db.SchoolEmailNotifications.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (row == null) return NotFound();
        if (row.Status is not ("Failed" or "MissingEmail"))
            return Conflict(new { message = "Chỉ gửi lại email bị từ chối hoặc thiếu địa chỉ. Với kết quả không xác định, cần kiểm tra nhà cung cấp để tránh gửi trùng." });

        // Re-resolve the recipient using the recorded account, not a user-supplied address.
        var key = row.RecipientKind == "Student"
            ? await db.Students.Where(x => x.Id == row.RecipientId).Select(x => x.KeyId).SingleOrDefaultAsync()
            : await db.Teachers.Where(x => x.Id == row.RecipientId).Select(x => x.KeyId).SingleOrDefaultAsync();
        if (string.IsNullOrWhiteSpace(key) ||
            (!string.IsNullOrWhiteSpace(row.RecipientUserId) && row.RecipientUserId != key))
            return Conflict(new { message = "Không tìm thấy tài khoản gốc của người nhận." });
        var email = (await db.Users.Where(x => x.Id == key).Select(x => x.Email).SingleOrDefaultAsync())?.Trim();
        if (!SchoolEmailQueue.IsValidEmail(email))
            return Conflict(new { message = "Cần cập nhật email hợp lệ trong hồ sơ người nhận trước khi gửi lại." });

        var changed = await db.SchoolEmailNotifications
            .Where(x => x.Id == id && x.Status == row.Status && x.Attempts == row.Attempts)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RecipientEmail, email)
                .SetProperty(x => x.RecipientUserId, key)
                .SetProperty(x => x.Status, "Pending")
                .SetProperty(x => x.Error, (string?)null));
        if (changed != 1) return Conflict(new { message = "Email vừa được xử lý. Vui lòng tải lại." });
        audit.Record($"Yêu cầu gửi lại email ID={id}; sự kiện={row.EventType}.");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new { message = "Đã đưa email vào hàng đợi gửi lại." });
    }
}
