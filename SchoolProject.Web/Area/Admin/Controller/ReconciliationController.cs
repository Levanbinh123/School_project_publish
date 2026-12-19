using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/reconciliation")]
public class ReconciliationController(IUnitOfWork unitOfWork) : ControllerBase
{
    private sealed record Payment(int Id, int FeeId, int StudentId, decimal Amount, string Status, DateTime? PaidAt, string? Reference, string Provider);

    [HttpGet("summary")]
    public async Task<IActionResult> Summary(int sessionId, CancellationToken ct = default)
    {
        if (sessionId <= 0) return BadRequest(new { message = "Invalid session." });
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var fees = unitOfWork.GenericRepository<Fee>().Query().Where(f => f.SessionId == sessionId);
        var ids = fees.Select(f => f.Id);
        var sepay = unitOfWork.GenericRepository<SePayPayment>().Query().Where(p => ids.Contains(p.FeeId));
        var vnpay = unitOfWork.GenericRepository<VnPayPayment>().Query().Where(p => ids.Contains(p.FeeId));
        var gross = await sepay.Where(p => p.Status == "Paid" || p.Status == "RefundPending" || p.Status == "Refunded").SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
        gross += await vnpay.Where(p => p.Status == "Paid" || p.Status == "RefundPending" || p.Status == "Refunded").SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;
        var refunded = (await sepay.Where(p => p.Status == "Refunded").SumAsync(p => (decimal?)p.Amount, ct) ?? 0m) + (await vnpay.Where(p => p.Status == "Refunded").SumAsync(p => (decimal?)p.Amount, ct) ?? 0m);
        var pending = (await sepay.Where(p => p.Status == "RefundPending").SumAsync(p => (decimal?)p.Amount, ct) ?? 0m) + (await vnpay.Where(p => p.Status == "RefundPending").SumAsync(p => (decimal?)p.Amount, ct) ?? 0m);
        // Tiền mặt được ghi nhận thông qua Fee + phiếu thu, không có gateway payment.
        var cash = fees.Where(f => f.PaymentMethod == "CASH" && f.PaidAt != null &&
            f.TransactionId != null && f.TransactionId.Trim() != "" && f.TotalAmount > 0);
        gross += await cash.SumAsync(f => (decimal?)f.TotalAmount, ct) ?? 0m;
        refunded += await cash.Where(f => f.FundsStatus == "Refunded").SumAsync(f => (decimal?)f.TotalAmount, ct) ?? 0m;
        pending += await cash.Where(f => f.FundsStatus == "RefundPending").SumAsync(f => (decimal?)f.TotalAmount, ct) ?? 0m;
        var cashAwaiting = await cash.CountAsync(f => f.FundsStatus == "Held" || f.FundsStatus == "TransferPending", ct);
        var total = await fees.CountAsync(ct);
        var cashFees = await fees.CountAsync(f => f.PaymentMethod == "CASH", ct);
        await transaction.CommitAsync(ct);
        return Ok(new { sessionId, scope = "session", total, cashFees, cashAwaiting, cashVerified = false, grossRecorded = gross, refundedRecorded = refunded, refundPending = pending, netRecorded = gross - refunded });
    }

    [HttpGet]
    public async Task<IActionResult> Get(int sessionId, int page = 1, int pageSize = 50, bool flaggedOnly = false, CancellationToken ct = default)
    {
        if (sessionId <= 0 || page < 1 || page > 100000 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Invalid session or pagination." });
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var query = unitOfWork.GenericRepository<Fee>().Query().Where(f => f.SessionId == sessionId);
        if (flaggedOnly)
        {
            var sp = unitOfWork.GenericRepository<SePayPayment>().Query();
            var vp = unitOfWork.GenericRepository<VnPayPayment>().Query();
            query = query.Where(f => (f.PaymentMethod == "CASH" &&
                    (f.PaidAt == null || f.TransactionId == null || f.TransactionId.Trim() == "" || f.TotalAmount <= 0))
                || sp.Any(p => p.FeeId == f.Id && (p.Status == "Paid" || p.Status == "RefundPending" || p.Status == "Refunded") && (p.StudentId != f.StudentId || p.PaidAt == null || p.Amount <= 0 || p.TransactionId == null || p.TransactionId.Trim() == ""))
                || vp.Any(p => p.FeeId == f.Id && (p.Status == "Paid" || p.Status == "RefundPending" || p.Status == "Refunded") && (p.StudentId != f.StudentId || p.PaidAt == null || p.Amount <= 0 || p.TransactionNo == null || p.TransactionNo.Trim() == ""))
                || sp.Count(p => p.FeeId == f.Id && (p.Status == "Paid" || p.Status == "RefundPending")) + vp.Count(p => p.FeeId == f.Id && (p.Status == "Paid" || p.Status == "RefundPending")) +
                    (f.PaymentMethod == "CASH" && f.PaidAt != null && f.FundsStatus != "Refunded" ? 1 : 0) > 1
                || (f.Status == "Paid" && f.PaymentMethod != "CASH" && (sp.Where(p => p.FeeId == f.Id && (p.Status == "Paid" || p.Status == "RefundPending")).Sum(p => (decimal?)p.Amount) ?? 0m) + (vp.Where(p => p.FeeId == f.Id && (p.Status == "Paid" || p.Status == "RefundPending")).Sum(p => (decimal?)p.Amount) ?? 0m) != f.TotalAmount)
                || (f.Status != "Paid" && (sp.Where(p => p.FeeId == f.Id && p.Status == "Paid").Sum(p => (decimal?)p.Amount) ?? 0m) + (vp.Where(p => p.FeeId == f.Id && p.Status == "Paid").Sum(p => (decimal?)p.Amount) ?? 0m) > 0m)
                || (f.PaymentMethod != "CASH" && f.FundsStatus == "RefundPending" && (sp.Where(p => p.FeeId == f.Id && p.Status == "RefundPending").Sum(p => (decimal?)p.Amount) ?? 0m) + (vp.Where(p => p.FeeId == f.Id && p.Status == "RefundPending").Sum(p => (decimal?)p.Amount) ?? 0m) == 0m)
                || sp.Any(p => p.FeeId == f.Id && p.Status == "Voided" && p.PaidAt != null)
                || vp.Any(p => p.FeeId == f.Id && p.Status == "Voided" && p.PaidAt != null));
        }
        var total = await query.CountAsync(ct);
        var fees = await query.OrderBy(f => f.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var ids = fees.Select(f => f.Id).ToArray();
        var sepay = await unitOfWork.GenericRepository<SePayPayment>().Query().Where(p => ids.Contains(p.FeeId))
            .Select(p => new { p.Id, p.FeeId, p.StudentId, p.Amount, p.Status, p.PaidAt, p.TransactionId }).ToListAsync(ct);
        var vnpay = await unitOfWork.GenericRepository<VnPayPayment>().Query().Where(p => ids.Contains(p.FeeId))
            .Select(p => new { p.Id, p.FeeId, p.StudentId, p.Amount, p.Status, p.PaidAt, p.TransactionNo }).ToListAsync(ct);
        var payments = sepay.Select(p => new Payment(p.Id, p.FeeId, p.StudentId, p.Amount, p.Status, p.PaidAt, p.TransactionId, "sepay"))
            .Concat(vnpay.Select(p => new Payment(p.Id, p.FeeId, p.StudentId, p.Amount, p.Status, p.PaidAt, p.TransactionNo, "vnpay"))).ToLookup(p => p.FeeId);
        var rows = fees.Select(f => {
            var all = payments[f.Id].ToList();
            bool cashValid = f.PaymentMethod == "CASH" && f.PaidAt != null &&
                !string.IsNullOrWhiteSpace(f.TransactionId) && f.TotalAmount > 0;
            if (cashValid)
                all.Add(new Payment(f.Id, f.Id, f.StudentId, f.TotalAmount,
                    f.FundsStatus is "RefundPending" or "Refunded" ? f.FundsStatus : "Paid",
                    f.PaidAt, f.TransactionId, "cash"));
            var received = all.Where(p => p.Status is "Paid" or "RefundPending" or "Refunded").ToList();
            var gross = received.Sum(p => p.Amount);
            var refunded = received.Where(p => p.Status == "Refunded").Sum(p => p.Amount);
            var pending = received.Where(p => p.Status == "RefundPending").Sum(p => p.Amount);
            var net = gross - refunded;
            var flags = new List<string>();
            if (f.PaymentMethod == "CASH" && !cashValid) flags.Add("CASH_NOT_VERIFIED");
            if (received.Any(p => p.StudentId != f.StudentId)) flags.Add("STUDENT_MISMATCH");
            if (received.Any(p => p.PaidAt == null || p.Amount <= 0 || string.IsNullOrWhiteSpace(p.Reference))) flags.Add("INCOMPLETE_PAYMENT_RECORD");
            if (received.Count(p => p.Status != "Refunded") > 1) flags.Add("MULTIPLE_UNREFUNDED_PAYMENTS");
            if (f.Status == "Paid" && f.PaymentMethod != "CASH" && net != f.TotalAmount) flags.Add("PAID_AMOUNT_MISMATCH");
            if (f.Status != "Paid" && net > 0 && pending != net) flags.Add("UNALLOCATED_RECEIPT");
            if (f.PaymentMethod != "CASH" && f.FundsStatus == "RefundPending" && pending == 0) flags.Add("REFUND_NOT_MATCHED");
            if (all.Any(p => p.Status == "Voided" && p.PaidAt != null)) flags.Add("VOID_REVIEW");
            return new { feeId = f.Id, f.StudentId, f.Status, f.FundsStatus, f.PaymentMethod, expected = f.TotalAmount,
                grossRecorded = gross, refundedRecorded = refunded, refundPending = pending, netRecorded = net,
                heldInvoiceAmount = f.FundsStatus == "Held" ? f.TotalAmount : 0m,
                transferPendingInvoiceAmount = f.FundsStatus == "TransferPending" ? f.TotalAmount : 0m,
                transferredInvoiceAmount = f.FundsStatus == "Transferred" ? f.TotalAmount : 0m,
                flags, payments = all };
        }).ToList();
        await transaction.CommitAsync(ct);
        return Ok(new { sessionId, page, pageSize, total, flaggedOnly, scope = "page", cashVerified = false,
            summary = new { grossRecorded = rows.Sum(r => r.grossRecorded), refundedRecorded = rows.Sum(r => r.refundedRecorded),
                refundPending = rows.Sum(r => r.refundPending), netRecorded = rows.Sum(r => r.netRecorded), flaggedFees = rows.Count(r => r.flags.Count > 0) }, rows });
    }
}
