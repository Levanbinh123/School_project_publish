using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolProject.Servies;
using SchoolProject.Utilities;
using System.Security.Claims;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController, Authorize(Roles = "Student"), Route("api/student/fees/{feeId:int}/payment-evidence")]
public class StudentPaymentEvidenceController(StudentPaymentEvidenceService evidence) : ControllerBase
{
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(SettlementEvidencePolicy.MaxBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = SettlementEvidencePolicy.MaxBytes + 65536)]
    public async Task<IActionResult> Upload(int feeId, [FromForm] IFormFile? file, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (file == null || file.Length <= 0 || file.Length > SettlementEvidencePolicy.MaxBytes)
            return BadRequest(new { message = "Chọn ảnh PNG, JPG hoặc PDF tối đa 2 MB." });
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        try
        {
            var result = await evidence.UploadAsync(userId, feeId, file.FileName, buffer.ToArray());
            return Ok(new { message = "Đã nộp minh chứng. Trạng thái thanh toán không thay đổi.", data = result });
        }
        catch (FeeOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet]
    public async Task<IActionResult> Download(int feeId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var file = await evidence.DownloadForStudentAsync(userId, feeId);
        if (file == null) return NotFound(new { message = "Không tìm thấy minh chứng." });
        Response.Headers["Cache-Control"] = "no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Data, "application/octet-stream", file.FileName);
    }
}

[ApiController, Authorize(Roles = "Admin"), Route("api/admin/fees/{feeId:int}/student-evidence")]
public class AdminStudentEvidenceController(StudentPaymentEvidenceService evidence) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Download(int feeId)
    {
        var file = await evidence.DownloadForAdminAsync(feeId);
        if (file == null) return NotFound(new { message = "Sinh viên chưa nộp minh chứng." });
        Response.Headers["Cache-Control"] = "no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Data, "application/octet-stream", file.FileName);
    }
}
