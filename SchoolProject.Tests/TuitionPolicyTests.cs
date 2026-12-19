using SchoolProject.Models;
using SchoolProject.Utilities;
using Xunit;

public class TuitionPolicyTests
{
    [Theory]
    [InlineData("Unpaid", "NotReceived", true)]
    [InlineData("Paid", "Held", true)]
    [InlineData("Paid", "TransferPending", true)]
    [InlineData("Paid", "Transferred", true)]
    [InlineData("Cancelled", "NotReceived", false)]
    [InlineData("Paid", "RefundPending", false)]
    [InlineData("Cancelled", "Refunded", false)]
    public void ReceivableExcludesCancelledAndRefunds(string status, string funds, bool expected)
    {
        Assert.Equal(expected, TuitionPolicy.IsReceivable(new Fee { Status = status, FundsStatus = funds }));
    }

    [Theory]
    [InlineData("Paid", "Held", true)]
    [InlineData("Paid", "TransferPending", true)]
    [InlineData("Paid", "Transferred", false)]
    [InlineData("Paid", "RefundPending", false)]
    [InlineData("Cancelled", "Refunded", false)]
    [InlineData("Unpaid", "Held", false)]
    public void OnlyUnsettledPaidFeesCanBeReconciled(string status, string funds, bool expected)
    {
        var f = new Fee { Status = status, FundsStatus = funds, TotalAmount = 1000000,
            PaidAt = DateTime.Now, TransactionId = "TEST-RECEIPT" };
        Assert.Equal(expected, TuitionPolicy.CanReconcile(f));
        f.TransferredAt = DateTime.Now;
        Assert.False(TuitionPolicy.CanReconcile(f));
        f.TransferredAt = null;
        f.TransactionId = null;
        Assert.False(TuitionPolicy.CanReconcile(f));
    }
}
