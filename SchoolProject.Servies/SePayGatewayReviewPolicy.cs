using System.Globalization;
using System.Text.Json;
using SchoolProject.Models;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies;

public static class SePayGatewayReviewPolicy
{
    public static string? Text(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var v) ||
            v.ValueKind != JsonValueKind.String) return null;
        var s = v.GetString();
        return s != null && s.Length <= 200 && !s.Any(char.IsControl) ? s : null;
    }

    private static decimal? Amount(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out var n)) return n;
        if (v.ValueKind == JsonValueKind.String &&
            decimal.TryParse(v.GetString(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var d)) return d;
        return null;
    }

    public static SePayVerificationViewModel Initial(Fee fee, SePayPayment payment, string environment) =>
        new() { FeeId = fee.Id, PaymentId = payment.Id, Environment = environment,
            LocalInvoice = payment.OrderInvoiceNumber, LocalOrderId = payment.SePayOrderId,
            LocalTransactionReference = payment.TransactionId, LocalAmount = payment.Amount,
            LocalStatus = payment.Status, FeeAmount = fee.TotalAmount };

    public static SePayVerificationViewModel Compare(Fee fee, SePayPayment payment, string environment,
        string requestedOrderId, JsonElement detail) =>
        Compare(fee, payment, environment, requestedOrderId, detail, false);

    // An alternate order ID is considered only on the verified exact-invoice route
    // after the original order detail returned 404. It must still prove the exact IPN transaction.
    internal static SePayVerificationViewModel Compare(Fee fee, SePayPayment payment, string environment,
        string requestedOrderId, JsonElement detail, bool recoveredAfter404)
    {
        var result = Initial(fee, payment, environment) with {
            RemoteInvoice = Text(detail, "order_invoice_number"), RemoteOrderId = Text(detail, "order_id"),
            RemoteOrderStatus = Text(detail, "order_status"), RemoteOrderAmount = Amount(detail, "order_amount"),
            RemoteCurrency = Text(detail, "order_currency")
        };
        var alternateOrderId = !string.IsNullOrWhiteSpace(payment.SePayOrderId) &&
            result.RemoteOrderId != payment.SePayOrderId;
        if (result.RemoteOrderId != requestedOrderId ||
            (alternateOrderId && !recoveredAfter404) ||
            string.IsNullOrWhiteSpace(payment.OrderInvoiceNumber) || result.RemoteInvoice != payment.OrderInvoiceNumber)
            return result with { Status = "Mismatch", Message = "Mã đơn hoặc mã hóa đơn SePay không khớp." };
        if (result.RemoteOrderAmount != payment.Amount || result.RemoteOrderAmount != fee.TotalAmount ||
            result.RemoteCurrency != "VND" || payment.Amount <= 0)
            return result with { Status = "Mismatch", Message = "Số tiền hoặc loại tiền không khớp học phí/giao dịch." };

        if (result.RemoteOrderStatus is "AUTHENTICATION_NOT_NEEDED" or "CANCELLED")
            return result with { Status = "NotPaid", Message = "Đơn SePay chưa thanh toán hoặc đã hủy." };
        if (result.RemoteOrderStatus != "CAPTURED")
            return result with { Status = alternateOrderId ? "ReviewRequired" : "Inconclusive", Message = "Trạng thái đơn SePay chưa xác định được." };
        if (!detail.TryGetProperty("transactions", out var transactions) || transactions.ValueKind != JsonValueKind.Array)
            return result with { Status = alternateOrderId ? "ReviewRequired" : "Inconclusive", Message = "SePay chưa trả lịch sử giao dịch để so sánh." };
        var rows = transactions.EnumerateArray().ToArray();
        var approved = rows.Where(t => Text(t, "transaction_status") == "APPROVED" &&
            Text(t, "transaction_type") == "PAYMENT").ToArray();
        // Void/refund or ambiguous multiple successful payments require manual investigation.
        if (approved.Length != 1 || rows.Any(t => Text(t, "transaction_type") != "PAYMENT" ||
            Text(t, "transaction_status") is "VOIDED" or "REFUNDED" or "CANCELLED"))
            return result with { Status = alternateOrderId ? "ReviewRequired" : "Inconclusive", Message = "Không xác định được một giao dịch thanh toán thành công duy nhất." };

        var tx = approved[0];
        result = result with {
            // The order detail API may omit transaction_id; 'id' is not assumed to be the IPN transaction_id.
            RemoteTransactionReference = Text(tx, "transaction_id"), RemoteTransactionAmount = Amount(tx, "transaction_amount"),
            RemoteTransactionStatus = Text(tx, "transaction_status"), RemoteTransactionDate = Text(tx, "transaction_date")
        };
        if (result.RemoteTransactionAmount != payment.Amount || Text(tx, "transaction_currency") != "VND")
            return result with { Status = "Mismatch", Message = "Số tiền hoặc loại tiền của giao dịch SePay không khớp." };
        if (!string.IsNullOrWhiteSpace(payment.TransactionId) && !string.IsNullOrWhiteSpace(result.RemoteTransactionReference) &&
            payment.TransactionId != result.RemoteTransactionReference)
            return result with { Status = "Mismatch", Message = "Mã giao dịch SePay khác mã đã ghi nhận qua IPN." };
        if (payment.Status is "RefundPending" or "Refunded" or "Voided" ||
            fee.FundsStatus is "RefundPending" or "Refunded")
            return result with { Status = "ReviewRequired", Message = "Đã thu nhưng có trạng thái hoàn/hủy; kiểm tra thủ công." };
        if (payment.Status != "Paid" || fee.Status != "Paid" || fee.PaymentMethod != "SEPAY" ||
            string.IsNullOrWhiteSpace(payment.TransactionId) || fee.TransactionId != payment.TransactionId)
            return result with { Status = "NotRecorded", Message = "SePay báo đã thanh toán nhưng khoản thu nội bộ chưa khớp. Kiểm tra IPN; không tự đánh dấu đã thu." };
        if (string.IsNullOrWhiteSpace(result.RemoteTransactionReference))
            return alternateOrderId
                ? result with { Status = "Mismatch", Message = "Tìm thấy hóa đơn nhưng mã đơn khác dữ liệu nội bộ và thiếu mã giao dịch IPN để xác minh. Không xác nhận đối soát." }
                : result with { Status = "OrderMatched", Message = "Khớp đơn, hóa đơn, số tiền và trạng thái; SePay không trả mã giao dịch IPN để kiểm tra toàn bộ." };
        if (alternateOrderId)
            return result with { Status = "Matched", Message = "Tìm lại theo mã hóa đơn: mã đơn SePay khác mã đã lưu, nhưng khớp chính xác mã giao dịch IPN, hóa đơn, số tiền và trạng thái. Giữ nguyên mã đơn nội bộ để lưu vết." };
        return result with { Status = "Matched", Message = "Khớp đơn, hóa đơn, mã giao dịch, số tiền và trạng thái trên Cổng thanh toán." };
    }
}
