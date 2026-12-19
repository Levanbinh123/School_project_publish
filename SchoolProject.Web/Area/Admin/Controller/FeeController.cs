using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolProject.Servies;
using SchoolProject.ViewModels;

namespace SchoolProject.Web.Area.Admin.Controller
{
    [ApiController]
    [Route("api/admin/fees")]
    [Authorize(Roles = "Admin")]
    public class FeeController : ControllerBase
    {
        private readonly IFeeService _feeService;

        public FeeController(IFeeService feeService)
        {
            _feeService = feeService;
        }

        // =====================================================
        // GET ALL FEES
        // GET: api/admin/fees
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var result = await _feeService.GetAllFees();

                return Ok(result);
            }
            catch (FeeOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        // =====================================================
        // GET FEE BY ID
        // GET: api/admin/fees/{id}
        // =====================================================

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var result = await _feeService.GetFeeById(id);

                if (result == null)
                {
                    return NotFound(new
                    {
                        message = "Không tìm thấy học phí."
                    });
                }

                return Ok(result);
            }
            catch (FeeOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        // =====================================================
        // CREATE FEE
        // POST: api/admin/fees
        // =====================================================

        [HttpPost]
        public async Task<IActionResult> Create(
            [FromBody] CreateFeeViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var result =
                    await _feeService.CreateFee(vm);

                return Ok(new
                {
                    message = "Tạo học phí thành công.",
                    data = result
                });
            }
            catch (FeeOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        // =====================================================
        // UPDATE FEE
        // PUT: api/admin/fees/{id}
        // =====================================================

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(
            int id,
            [FromBody] UpdateFeeViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                var result =
                    await _feeService.UpdateFee(id, vm);

                return Ok(new
                {
                    message = "Cập nhật học phí thành công.",
                    data = result
                });
            }
            catch (FeeOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        [HttpPost("{id:int}/confirm-cash")]
        public async Task<IActionResult> ConfirmCash(int id, ConfirmCashFeeViewModel vm)
        {
            try
            {
                var result = await _feeService.ConfirmCash(id, vm);
                return Ok(new { message = "Đã ghi nhận thu tiền mặt.", data = result });
            }
            catch (FeeOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        [HttpGet("{id:int}/settlement-review")]
        public async Task<IActionResult> SettlementReview(int id)
        {
            var result = await _feeService.GetSettlementReview(id);
            Response.Headers["Cache-Control"] = "no-store";
            return result == null ? NotFound(new { message = "Không tìm thấy học phí." }) : Ok(result);
        }

        [HttpGet("{id:int}/settlement-statement")]
        public async Task<IActionResult> SettlementStatement(int id, [FromServices] IConfiguration configuration)
        {
            Response.Headers["Cache-Control"] = "no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            var review = await _feeService.GetSettlementReview(id);
            if (review == null) return NotFound(new { message = "Không tìm thấy học phí." });
            var statement = SettlementStatementPolicy.Build(review);
            if (statement == null)
                return Conflict(new { message = "Chưa có hồ sơ đối soát đầy đủ để xuất phiếu PDF. Vui lòng kiểm tra mã, chứng từ và lịch sử xác nhận." });
            var pdf = SchoolProject.Web.Reports.SettlementStatementPdf.Render(statement,
                configuration["Reports:InstitutionName"], configuration["Reports:InstitutionAddress"], DateTime.Now);
            return File(pdf, "application/pdf", statement.Snapshot.Code + ".pdf");
        }

        [HttpGet("{id:int}/settlement-evidence")]
        public async Task<IActionResult> SettlementEvidence(int id)
        {
            var file = await _feeService.GetSettlementEvidence(id);
            if (file == null) return NotFound(new { message = "Chưa có chứng từ đính kèm." });
            Response.Headers["Cache-Control"] = "no-store";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            // Always an authenticated download, not an inline/public document.
            return File(file.Data, "application/octet-stream", file.FileName);
        }

        [HttpPost("{id:int}/confirm-settlement")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(2 * 1024 * 1024 + 65536)]
        [RequestFormLimits(MultipartBodyLengthLimit = 2 * 1024 * 1024 + 65536)]
        public async Task<IActionResult> ConfirmSettlement(int id, [FromForm] ConfirmSettlementViewModel vm,
            [FromForm] IFormFile? evidence, [FromServices] SePayVerificationService verification, CancellationToken cancellationToken)
        {
            if (evidence == null || evidence.Length <= 0 ||
                evidence.Length > SchoolProject.Utilities.SettlementEvidencePolicy.MaxBytes)
                return BadRequest(new { message = "Đính kèm chứng từ PNG, JPG hoặc PDF tối đa 2 MB." });
            using var stream = new MemoryStream((int)evidence.Length);
            await evidence.CopyToAsync(stream, cancellationToken);
            try
            {
                var bytes = stream.ToArray();
                if (SchoolProject.Utilities.SettlementEvidencePolicy.Check(evidence.FileName, bytes) == null)
                    return BadRequest(new { message = "Chứng từ không đúng định dạng PNG, JPG hoặc PDF." });
                if (vm.Amount <= 0 || (vm.Reference?.Trim().Length ?? 0) > 80 || (vm.Reference?.Any(char.IsControl) ?? false))
                    return BadRequest(new { message = "Nhập số tiền và mã chứng từ thực tế hợp lệ (nếu có)." });
                // The service decides whether blank manual reference is allowed only after fresh server verification.
                var gatewayCheck = await verification.VerifyForSettlementAsync(id, cancellationToken);
                var result = await _feeService.ConfirmSettlement(id, vm, evidence.FileName, bytes, gatewayCheck);
                return Ok(new { message = "Đã xác nhận đối soát khoản thu và lưu chứng từ.", data = result });
            }
            catch (FeeOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }

        // =====================================================
        // DELETE FEE
        // DELETE: api/admin/fees/{id}
        // =====================================================

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var result =
                    await _feeService.DeleteFee(id);

                if (!result)
                {
                    return NotFound(new
                    {
                        message = "Không tìm thấy học phí."
                    });
                }

                return Ok(new
                {
                    message = "Xóa học phí thành công."
                });
            }
            catch (FeeOperationException ex)
            {
                return Conflict(new { message = ex.Message });
            }
        }
    }
}