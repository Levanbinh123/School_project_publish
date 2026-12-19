using SchoolProject.Models;
namespace SchoolProject.Utilities;

public static class StudentEvidencePolicy
{
    // Photo is optional. An unresolved attempt may receive a photo without marking the fee paid.
    public static bool CanUpload(Fee fee, bool hasOnlineAttempt) =>
        fee.TransferredAt == null && fee.RefundedAt == null &&
        fee.FundsStatus is not ("Transferred" or "RefundPending" or "Refunded") &&
        ((fee.Status == "Paid" && fee.PaidAt != null && fee.PaymentMethod is ("SEPAY" or "VNPAY" or "CASH")) ||
         (fee.Status is ("Unpaid" or "Pending" or "Overdue") && fee.FundsStatus == "NotReceived" && hasOnlineAttempt));
}
