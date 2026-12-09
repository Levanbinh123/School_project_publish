using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController]
[Route("api/accountant/refunds")]
[Authorize(Roles = "Accountant")]
public class RefundController(IUnitOfWork unitOfWork, IAuditService audit) : ControllerBase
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
        return Ok(new { sepay, vnpay });
    }

    [HttpGet("history")]
    public IActionResult History(string provider = "sepay", int page = 1, int pageSize = 30)
    {
        if (page < 1 || page > 100000 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Invalid pagination." });
        var skip = (page - 1) * pageSize;
        if (provider == "sepay")
            return Ok(unitOfWork.GenericRepository<SePayPayment>().Query()
                .Where(p => p.Status == "Refunded")
                .OrderByDescending(p => p.RefundedAt).ThenByDescending(p => p.Id)
                .Skip(skip).Take(pageSize)
                .Select(p => new { p.Id, p.FeeId, p.StudentId, p.Amount, p.PaidAt, p.RefundedAt, p.Status, Reference = p.TransactionId, p.RefundTransactionNo }).ToList());
        if (provider == "vnpay")
            return Ok(unitOfWork.GenericRepository<VnPayPayment>().Query()
                .Where(p => p.Status == "Refunded")
                .OrderByDescending(p => p.RefundedAt).ThenByDescending(p => p.Id)
                .Skip(skip).Take(pageSize)
                .Select(p => new { p.Id, p.FeeId, p.StudentId, p.Amount, p.PaidAt, p.RefundedAt, p.Status, Reference = p.TransactionNo, p.RefundTransactionNo }).ToList());
        return BadRequest(new { message = "Invalid provider." });
    }

    // Records an externally completed refund; never initiates a bank transfer.
    [HttpPost("{provider}/{feeId:int}/{paymentId:int}/confirm")]
    public async Task<IActionResult> Confirm(string provider, int feeId, int paymentId, Confirmation vm)
    {
        provider = provider.ToLowerInvariant();
        var reference = vm.Reference.Trim();
        if ((provider != "sepay" && provider != "vnpay") || feeId <= 0 || paymentId <= 0 ||
            vm.Amount <= 0 || string.IsNullOrWhiteSpace(reference) || reference.Any(char.IsControl))
            return BadRequest(new { message = "Invalid refund confirmation." });

        await using var transaction = await unitOfWork.BeginTransactionAsync();
        await unitOfWork.LockFeeAsync(feeId);
        var fee = await unitOfWork.GenericRepository<Fee>().GetByIdAsync(f => f.Id == feeId, disabledTracking: false);
        if (fee == null) return NotFound();
        var sepay = unitOfWork.GenericRepository<SePayPayment>().Query(false).Where(p => p.FeeId == feeId).ToList();
        var vnpay = unitOfWork.GenericRepository<VnPayPayment>().Query(false).Where(p => p.FeeId == feeId).ToList();
        var referenceUsed = provider == "sepay"
            ? unitOfWork.GenericRepository<SePayPayment>().Query().Any(p => p.RefundTransactionNo == reference)
            : unitOfWork.GenericRepository<VnPayPayment>().Query().Any(p => p.RefundTransactionNo == reference);
        if (referenceUsed) return Conflict(new { message = "Refund reference already used." });
        var now = DateTime.Now;
        if (provider == "sepay")
        {
            var p = sepay.SingleOrDefault(x => x.Id == paymentId && x.StudentId == fee.StudentId);
            if (p == null) return NotFound();
            if (p.Status != "RefundPending" || p.PaidAt == null || p.Amount != vm.Amount)
                return Conflict(new { message = "Payment is not eligible for this refund." });
            p.Status = "Refunded";
            p.RefundedAt = now;
            p.RefundTransactionNo = reference;
        }
        else
        {
            var p = vnpay.SingleOrDefault(x => x.Id == paymentId && x.StudentId == fee.StudentId);
            if (p == null) return NotFound();
            if (p.Status != "RefundPending" || p.PaidAt == null || p.Amount != vm.Amount)
                return Conflict(new { message = "Payment is not eligible for this refund." });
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
        audit.Record($"Refund confirmed: provider={provider}; fee={feeId}; payment={paymentId}; amount={vm.Amount}; reference={reference}");
        try { await unitOfWork.SaveAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlConnector.MySqlException { Number: 1062 })
        {
            await transaction.RollbackAsync();
            return Conflict(new { message = "Duplicate refund reference or conflicting data." });
        }
        await transaction.CommitAsync();
        return Ok(new { message = "Refund confirmation recorded.", feeId, paymentId, provider });
    }
}
