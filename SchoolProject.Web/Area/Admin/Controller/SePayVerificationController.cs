using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolProject.Servies;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController, Authorize(Roles = "Admin")]
[Route("api/admin/fees/{feeId:int}/sepay/{paymentId:int}/verification")]
public class SePayVerificationController(SePayVerificationService verification) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Verify(int feeId, int paymentId, CancellationToken cancellationToken)
    {
        var result = await verification.VerifyAsync(feeId, paymentId, cancellationToken);
        Response.Headers["Cache-Control"] = "no-store";
        return result == null ? NotFound(new { message = "Không tìm thấy giao dịch của khoản học phí." }) : Ok(result);
    }
}
