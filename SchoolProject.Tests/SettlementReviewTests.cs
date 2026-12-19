using System.Text;
using SchoolProject.Models;
using SchoolProject.Utilities;
using Xunit;

public class SettlementReviewTests
{
    private static Fee PaidFee() => new() {
        Id = 10, StudentId = 11, TotalAmount = 1500000, Status = "Paid",
        FundsStatus = "TransferPending", PaymentMethod = "SEPAY",
        TransactionId = "TX1", PaidAt = DateTime.UtcNow
    };

    private static SePayPayment Payment(Fee fee) => new() {
        FeeId = fee.Id, StudentId = fee.StudentId, Amount = fee.TotalAmount,
        TransactionId = fee.TransactionId, Status = "Paid", PaidAt = DateTime.UtcNow
    };

    [Fact]
    public void ValidPaymentMatchesAndReturnsRecordedAmount()
    {
        var fee = PaidFee();
        var result = SettlementReviewPolicy.Review(fee, new[] { Payment(fee) }, Array.Empty<VnPayPayment>());
        Assert.Null(result.BlockReason);
        Assert.Equal<decimal?>(fee.TotalAmount, result.RecordedAmount);
    }

    [Fact]
    public void WrongStudentOrAmountCannotConfirm()
    {
        var fee = PaidFee();
        var payment = Payment(fee);
        payment.StudentId++;
        Assert.NotNull(SettlementReviewPolicy.Review(fee, new[] { payment }, Array.Empty<VnPayPayment>()).BlockReason);
        payment.StudentId = fee.StudentId;
        payment.Amount--;
        var result = SettlementReviewPolicy.Review(fee, new[] { payment }, Array.Empty<VnPayPayment>());
        Assert.NotNull(result.BlockReason);
        Assert.Equal<decimal?>(payment.Amount, result.RecordedAmount);
    }

    [Fact]
    public void DuplicateOrPendingRefundCannotConfirm()
    {
        var fee = PaidFee();
        var other = Payment(fee);
        other.TransactionId = "TX2";
        Assert.NotNull(SettlementReviewPolicy.Review(fee, new[] { Payment(fee), other }, Array.Empty<VnPayPayment>()).BlockReason);
        other.Status = "RefundPending";
        Assert.NotNull(SettlementReviewPolicy.Review(fee, new[] { Payment(fee), other }, Array.Empty<VnPayPayment>()).BlockReason);
        other.Status = "Refunded";
        Assert.Null(SettlementReviewPolicy.Review(fee, new[] { Payment(fee), other }, Array.Empty<VnPayPayment>()).BlockReason);
        other.Status = "Voided";
        Assert.NotNull(SettlementReviewPolicy.Review(fee, new[] { Payment(fee), other }, Array.Empty<VnPayPayment>()).BlockReason);
    }

    [Fact]
    public void CashReceiptAndVnPaySupported()
    {
        var fee = PaidFee();
        fee.PaymentMethod = "CASH";
        Assert.Null(SettlementReviewPolicy.Review(fee, Array.Empty<SePayPayment>(), Array.Empty<VnPayPayment>()).BlockReason);
        fee.PaymentMethod = "VNPAY";
        var vp = new VnPayPayment {
            FeeId = fee.Id, StudentId = fee.StudentId, TransactionNo = "TX1", Amount = fee.TotalAmount,
            Status = "Paid", PaidAt = DateTime.UtcNow
        };
        Assert.Null(SettlementReviewPolicy.Review(fee, Array.Empty<SePayPayment>(), new[] { vp }).BlockReason);
    }

    [Fact]
    public void AttachmentValidationRejectsUnknownWrongTypeOrOversized()
    {
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aCfcAAAAASUVORK5CYII=");
        var file = SettlementEvidencePolicy.Check("../receipt.png", png);
        Assert.NotNull(file);
        Assert.Equal("receipt.png", file!.FileName);
        Assert.Equal("image/png", file.ContentType);
        Assert.Null(SettlementEvidencePolicy.Check("receipt.exe", png));
        Assert.Null(SettlementEvidencePolicy.Check("receipt.pdf", png));
        Assert.Null(SettlementEvidencePolicy.Check("receipt.png", Array.Empty<byte>()));
        Assert.Null(SettlementEvidencePolicy.Check("receipt.png", new byte[SettlementEvidencePolicy.MaxBytes + 1]));
        Assert.NotNull(SettlementEvidencePolicy.Check("test.pdf", Encoding.ASCII.GetBytes("%PDF-1.4\n%%EOF")));
    }
}
