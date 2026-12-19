using SchoolProject.Models;
namespace SchoolProject.Utilities;

public static class TuitionPolicy
{
    public static bool IsReceivable(Fee fee) =>
        fee.Status != "Cancelled" && fee.FundsStatus is not ("RefundPending" or "Refunded");

    public static bool CanReconcile(Fee fee) =>
        IsReceivable(fee) && fee.Status == "Paid" &&
        fee.FundsStatus is "Held" or "TransferPending" &&
        fee.TotalAmount > 0 && fee.PaidAt.HasValue && !fee.TransferredAt.HasValue &&
        !string.IsNullOrWhiteSpace(fee.TransactionId);
}
