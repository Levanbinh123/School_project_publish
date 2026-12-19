using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController]
[Route("api/admin/refunds")]
[Authorize(Roles = "Admin")]
public class RefundController(IUnitOfWork unitOfWork, IAuditService audit, SchoolEmailQueue emailQueue) : ControllerBase
{
    public sealed class Confirmation
    {
        [Required, StringLength(100, MinimumLength = 1)]
        public string Reference { get; set; } = "";
        public decimal Amount { get; set; }
    }

    [HttpGet("pending")]
    public IActionResult Pending()
    {
        var sepay = unitOfWork.GenericRepository<SePayPayment>()
            .Query().Where(p => p.Status == "RefundPending")
            .Select(p => new { p.Id, p.FeeId, p.StudentId, p.Amount, p.PaidAt, Reference = p.TransactionId }).ToList();
        var vnpay = unitOfWork.GenericRepository<VnPayPayment>()
            .Query().Where(p => p.Status == "RefundPending")
            .Select(p => new { p.Id, p.FeeId, p.StudentId, p.Amount, p.PaidAt, Reference = p.TransactionNo }).ToList();
        var cash = unitOfWork.GenericRepository<Fee>().Query()
            .Where(f => f.PaymentMethod == "CASH" && f.FundsStatus == "RefundPending" && f.PaidAt != null)
            .Select(f => new { f.Id, FeeId = f.Id, f.StudentId, Amount = f.TotalAmount,
                f.PaidAt, Reference = f.TransactionId }).ToList();
        return Ok(new { sepay, vnpay, cash });
    }

    private sealed record HistoryRow(int Id, int FeeId, int StudentId, decimal Amount,
        DateTime? PaidAt, DateTime? RefundedAt, string Status, string? Reference, string? RefundTransactionNo);

    [HttpGet("history")]
    public async Task<IActionResult> History(string provider = "sepay", int page = 1, int pageSize = 30)
    {
        if (page < 1 || page > 100000 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Bộ lọc không hợp lệ." });
        if (provider is not ("sepay" or "vnpay" or "cash"))
            return BadRequest(new { message = "Phương thức không hợp lệ." });
        var skip = (page - 1) * pageSize;
        var rows = provider switch
        {
            "sepay" => await unitOfWork.GenericRepository<SePayPayment>().Query()
                .Where(p => p.Status == "Refunded")
                .OrderByDescending(p => p.RefundedAt).ThenByDescending(p => p.Id)
                .Skip(skip).Take(pageSize)
                .Select(p => new HistoryRow(p.Id, p.FeeId, p.StudentId, p.Amount, p.PaidAt,
                    p.RefundedAt, p.Status, p.TransactionId, p.RefundTransactionNo)).ToListAsync(),
            "vnpay" => await unitOfWork.GenericRepository<VnPayPayment>().Query()
                .Where(p => p.Status == "Refunded")
                .OrderByDescending(p => p.RefundedAt).ThenByDescending(p => p.Id)
                .Skip(skip).Take(pageSize)
                .Select(p => new HistoryRow(p.Id, p.FeeId, p.StudentId, p.Amount, p.PaidAt,
                    p.RefundedAt, p.Status, p.TransactionNo, p.RefundTransactionNo)).ToListAsync(),
            _ => await unitOfWork.GenericRepository<Fee>().Query()
                .Where(f => f.PaymentMethod == "CASH" && f.FundsStatus == "Refunded")
                .OrderByDescending(f => f.RefundedAt).ThenByDescending(f => f.Id)
                .Skip(skip).Take(pageSize)
                .Select(f => new HistoryRow(f.Id, f.Id, f.StudentId, f.TotalAmount, f.PaidAt,
                    f.RefundedAt, "Refunded", f.TransactionId, null)).ToListAsync()
        };
        var feeIds = rows.Select(r => r.FeeId).Distinct().ToArray();
        var operation = FeeOperationAudit.RefundOperation(provider);
        var actions = feeIds.Length == 0 ? new List<AuditLog>() :
            await unitOfWork.GenericRepository<AuditLog>().Query()
                .Where(a => a.FeeId.HasValue && feeIds.Contains(a.FeeId.Value) && a.FeeOperation == operation)
                .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).ToListAsync();
        return Ok(rows.Select(row =>
        {
            var auditRow = actions.FirstOrDefault(a => a.FeeId == row.FeeId && a.PaymentId == row.Id);
            var reference = row.RefundTransactionNo;
            if (provider == "cash")
            {
                // Preserve compatibility with original cash refund audit records.
                var prefix = $"Hoàn tiền mặt: fee={row.Id};";
                var action = auditRow?.Action ?? unitOfWork.GenericRepository<AuditLog>().Query()
                    .Where(a => a.Action.StartsWith(prefix))
                    .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                    .Select(a => a.Action).FirstOrDefault();
                const string marker = "; reference=";
                var index = action?.IndexOf(marker, StringComparison.Ordinal) ?? -1;
                reference = index < 0 ? null : action![(index + marker.Length)..];
            }
            return new { row.Id, row.FeeId, row.StudentId, row.Amount, row.PaidAt, row.RefundedAt,
                row.Status, row.Reference, RefundTransactionNo = reference,
                ConfirmedBy = auditRow == null ? null : new SchoolProject.ViewModels.FeeOperationViewModel(
                    operation, row.FeeId, row.Id, auditRow.UserId, auditRow.ActorUserName, auditRow.ActorName, auditRow.CreatedAt) };
        }).ToList());
    }

    // Records an externally completed refund; never initiates a bank transfer.
    [HttpPost("{provider}/{feeId:int}/{paymentId:int}/confirm")]
    public async Task<IActionResult> Confirm(string provider, int feeId, int paymentId, Confirmation vm)
    {
        provider = provider.ToLowerInvariant();
        var reference = vm.Reference.Trim();
        if ((provider != "sepay" && provider != "vnpay" && provider != "cash") || feeId <= 0 || paymentId <= 0 ||
            vm.Amount <= 0 || string.IsNullOrWhiteSpace(reference) || reference.Any(char.IsControl))
            return BadRequest(new { message = "Invalid refund confirmation." });

        await using var transaction = await unitOfWork.BeginTransactionAsync();
        await unitOfWork.LockFeeAsync(feeId);
        var fee = await unitOfWork.GenericRepository<Fee>().GetByIdAsync(f => f.Id == feeId, disabledTracking: false);
        if (fee == null) return NotFound();
        if (provider == "cash")
        {
            if (paymentId == feeId && fee.PaymentMethod == "CASH" && fee.FundsStatus == "Refunded")
                return Conflict(new { message = await FeeOperationAudit.AlreadyProcessedAsync(unitOfWork, feeId,
                    FeeOperationAudit.RefundCash, paymentId, "xác nhận hoàn tiền") });
            if (paymentId != feeId || fee.PaymentMethod != "CASH" || fee.FundsStatus != "RefundPending" ||
                fee.PaidAt == null || fee.TotalAmount != vm.Amount)
                return Conflict(new { message = "Khoản tiền mặt không đủ điều kiện hoàn hoặc số tiền không khớp." });
            fee.FundsStatus = "Refunded";
            fee.Status = "Cancelled";
            fee.RefundedAt = DateTime.Now;
            // Original collection receipt stays in TransactionId. Refund reference is retained in AuditLogs.
            await audit.RecordFeeOperationAsync(feeId, FeeOperationAudit.RefundCash, paymentId, $"Hoàn tiền mặt: fee={feeId}; amount={vm.Amount}; reference={reference}");
            await emailQueue.QueueRefundAsync(fee, provider, paymentId, vm.Amount, reference);
            await unitOfWork.SaveAsync();
            await transaction.CommitAsync();
            return Ok(new { message = "Đã ghi nhận hoàn tiền mặt và tạo thông báo email.", feeId, paymentId, provider });
        }
        var sepay = unitOfWork.GenericRepository<SePayPayment>().Query(false).Where(p => p.FeeId == feeId).ToList();
        var vnpay = unitOfWork.GenericRepository<VnPayPayment>().Query(false).Where(p => p.FeeId == feeId).ToList();
        var referenceUsed = provider == "sepay"
            ? unitOfWork.GenericRepository<SePayPayment>().Query().Any(p => p.RefundTransactionNo == reference)
            : unitOfWork.GenericRepository<VnPayPayment>().Query().Any(p => p.RefundTransactionNo == reference);
        var now = DateTime.Now;
        if (provider == "sepay")
        {
            var p = sepay.SingleOrDefault(x => x.Id == paymentId && x.StudentId == fee.StudentId);
            if (p == null) return NotFound();
            if (p.Status == "Refunded")
                return Conflict(new { message = await FeeOperationAudit.AlreadyProcessedAsync(unitOfWork, feeId,
                    FeeOperationAudit.RefundOperation(provider), paymentId, "xác nhận hoàn tiền") });
            if (p.Status != "RefundPending" || p.PaidAt == null || p.Amount != vm.Amount)
                return Conflict(new { message = "Giao dịch không đủ điều kiện hoàn tiền hoặc số tiền không khớp." });
            if (referenceUsed) return Conflict(new { message = "Mã chứng từ hoàn tiền đã được sử dụng." });
            p.Status = "Refunded";
            p.RefundedAt = now;
            p.RefundTransactionNo = reference;
        }
        else
        {
            var p = vnpay.SingleOrDefault(x => x.Id == paymentId && x.StudentId == fee.StudentId);
            if (p == null) return NotFound();
            if (p.Status == "Refunded")
                return Conflict(new { message = await FeeOperationAudit.AlreadyProcessedAsync(unitOfWork, feeId,
                    FeeOperationAudit.RefundOperation(provider), paymentId, "xác nhận hoàn tiền") });
            if (p.Status != "RefundPending" || p.PaidAt == null || p.Amount != vm.Amount)
                return Conflict(new { message = "Giao dịch không đủ điều kiện hoàn tiền hoặc số tiền không khớp." });
            if (referenceUsed) return Conflict(new { message = "Mã chứng từ hoàn tiền đã được sử dụng." });
            p.Status = "Refunded";
            p.RefundedAt = now;
            p.RefundTransactionNo = reference;
        }
        // Do not cancel a valid paid fee merely because an extra payment was refunded.
        if (fee.FundsStatus == "RefundPending" &&
            fee.PaymentMethod != "CASH" &&
            !sepay.Any(p => p.Status == "Paid" || p.Status == "RefundPending") &&
            !vnpay.Any(p => p.Status == "Paid" || p.Status == "RefundPending"))
        {
            fee.FundsStatus = "Refunded";
            fee.Status = "Cancelled";
            fee.RefundedAt = now;
        }
        await audit.RecordFeeOperationAsync(feeId, FeeOperationAudit.RefundOperation(provider), paymentId, $"Refund confirmed: provider={provider}; fee={feeId}; payment={paymentId}; amount={vm.Amount}; reference={reference}");
        await emailQueue.QueueRefundAsync(fee, provider, paymentId, vm.Amount, reference);
        try { await unitOfWork.SaveAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        {
            await transaction.RollbackAsync();
            return Conflict(new { message = "Mã chứng từ hoàn tiền đã được sử dụng hoặc dữ liệu vừa thay đổi. Vui lòng tải lại." });
        }
        await transaction.CommitAsync();
        return Ok(new { message = "Đã ghi nhận hoàn tiền và tạo thông báo email.", feeId, paymentId, provider });
    }
}
