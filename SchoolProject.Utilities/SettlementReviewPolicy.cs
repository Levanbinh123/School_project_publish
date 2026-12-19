using SchoolProject.Models;
namespace SchoolProject.Utilities;

// Reviews recorded local payment data. Actual bank/cash receipt is confirmed by Admin separately.
public static class SettlementReviewPolicy
{
    public sealed record Result(decimal? RecordedAmount, string? BlockReason);

    public static Result Review(Fee fee, IReadOnlyList<SePayPayment> sepay, IReadOnlyList<VnPayPayment> vnpay)
    {
        var sp = sepay.Where(p => p.Status == "Paid").ToList();
        var vp = vnpay.Where(p => p.Status == "Paid").ToList();
        var cash = fee.PaymentMethod == "CASH" && fee.PaidAt.HasValue &&
            !string.IsNullOrWhiteSpace(fee.TransactionId) && fee.TotalAmount > 0;
        decimal? amount = null;
        bool matches = false;
        if (fee.PaymentMethod == "SEPAY")
        {
            var candidates = sp.Where(p => p.FeeId == fee.Id && p.StudentId == fee.StudentId &&
                p.TransactionId == fee.TransactionId && p.PaidAt.HasValue &&
                !string.IsNullOrWhiteSpace(p.TransactionId)).ToList();
            if (candidates.Count == 1) { amount = candidates[0].Amount; matches = true; }
        }
        else if (fee.PaymentMethod == "VNPAY")
        {
            var candidates = vp.Where(p => p.FeeId == fee.Id && p.StudentId == fee.StudentId &&
                p.TransactionNo == fee.TransactionId && p.PaidAt.HasValue &&
                !string.IsNullOrWhiteSpace(p.TransactionNo)).ToList();
            if (candidates.Count == 1) { amount = candidates[0].Amount; matches = true; }
        }
        else if (cash) { amount = fee.TotalAmount; matches = true; }

        if (sp.Count + vp.Count + (cash ? 1 : 0) > 1)
            return new(amount, "Có nhiều khoản thu còn hiệu lực. Kiểm tra và xử lý giao dịch thu trùng trước.");
        if (sepay.Any(p => p.Status == "RefundPending") || vnpay.Any(p => p.Status == "RefundPending"))
            return new(amount, "Còn giao dịch chờ hoàn tiền; cần xử lý trước khi đối soát.");
        if (sepay.Any(p => p.Status == "Voided" && p.PaidAt.HasValue))
            return new(amount, "Có giao dịch SePay đã hủy sau thanh toán; cần kiểm tra thủ công.");
        if (!matches)
            return new(amount, "Không tìm thấy khoản thu đã xác nhận khớp mã giao dịch và sinh viên.");
        if (amount != fee.TotalAmount || amount <= 0)
            return new(amount, "Số tiền giao dịch ghi nhận không khớp học phí.");
        return new(amount, null);
    }
}
