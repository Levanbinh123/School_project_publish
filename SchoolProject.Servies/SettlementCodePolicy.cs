using System.Globalization;
using SchoolProject.Models;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies;

public static class SettlementCodePolicy
{
    // The ID is the Fee primary key, not a daily counter. No race-prone MAX+1.
    // Format stays deterministic across cultures and application instances.
    public static string Create(int feeId, DateTime confirmedAt)
    {
        if (feeId <= 0) throw new ArgumentOutOfRangeException(nameof(feeId));
        return "DS-" + confirmedAt.ToString("yyyyMMdd", CultureInfo.InvariantCulture) +
            "-" + feeId.ToString("D6", CultureInfo.InvariantCulture);
    }

    public static string? VerifiedGatewayReference(Fee fee, SePayVerificationViewModel? check)
    {
        var reference = check?.RemoteTransactionReference;
        if (fee.PaymentMethod != "SEPAY" || fee.Status != "Paid" || fee.TotalAmount <= 0 ||
            check == null || check.Status != "Matched" ||
            check.FeeId != fee.Id || check.PaymentId <= 0 || check.LocalStatus != "Paid" ||
            string.IsNullOrWhiteSpace(fee.TransactionId) || string.IsNullOrWhiteSpace(reference) ||
            reference.Length > 200 || reference.Any(char.IsControl) ||
            check.LocalTransactionReference != fee.TransactionId || reference != fee.TransactionId ||
            check.LocalAmount != fee.TotalAmount || check.FeeAmount != fee.TotalAmount ||
            check.RemoteOrderAmount != fee.TotalAmount || check.RemoteTransactionAmount != fee.TotalAmount ||
            check.RemoteCurrency != "VND" || check.RemoteOrderStatus != "CAPTURED" ||
            check.RemoteTransactionStatus != "APPROVED")
            return null;

        // A gateway ID is not a bank statement reference; persist it in its own column.
        return reference;
    }
}
