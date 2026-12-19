using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;
using SchoolProject.Utilities;
using SchoolProject.Web.Area.Admin.Controller;
using Xunit;

namespace SchoolProject.Tests;

public class PaymentEvidenceAndSePayReviewTests
{
    private static Fee Fee() => new() { Id = 1, StudentId = 2, TotalAmount = 1500000,
        PaymentMethod = "SEPAY", TransactionId = "TX-123", Status = "Paid", FundsStatus = "Held", PaidAt = DateTime.Now };
    private static SePayPayment Payment() => new() { Id = 3, FeeId = 1, StudentId = 2, Amount = 1500000,
        Status = "Paid", OrderInvoiceNumber = "INV-123", SePayOrderId = "ORDER-123", TransactionId = "TX-123" };
    private const string Detail = """
      {"order_id":"ORDER-123","order_invoice_number":"INV-123","order_status":"CAPTURED","order_amount":"1500000.00","order_currency":"VND",
      "transactions":[{"id":"internal-id","transaction_id":"TX-123","transaction_type":"PAYMENT","transaction_amount":"1500000","transaction_currency":"VND","transaction_status":"APPROVED"}]}
      """;

    [Fact]
    public void EvidenceIsOptionalAndOnlyAllowedInEligibleStates()
    {
        var fee = Fee();
        Assert.True(StudentEvidencePolicy.CanUpload(fee, false));
        fee.Status = "Pending"; fee.PaidAt = null; fee.FundsStatus = "NotReceived";
        Assert.True(StudentEvidencePolicy.CanUpload(fee, true));
        Assert.False(StudentEvidencePolicy.CanUpload(fee, false));
        fee.Status = "Cancelled";
        Assert.False(StudentEvidencePolicy.CanUpload(fee, true));
        fee = Fee(); fee.TransferredAt = DateTime.Now;
        Assert.False(StudentEvidencePolicy.CanUpload(fee, true));
        fee = Fee(); fee.FundsStatus = "RefundPending";
        Assert.False(StudentEvidencePolicy.CanUpload(fee, true));
    }

    [Theory]
    [InlineData("https://pay.sepay.vn/v1/checkout/init", "Production")]
    [InlineData("https://pay-sandbox.sepay.vn/v1/checkout/init", "Sandbox")]
    [InlineData("https://pay.sepay.vn.example.com/v1/checkout/init", null)]
    [InlineData("http://pay.sepay.vn/v1/checkout/init", null)]
    [InlineData("https://evil.invalid/v1/checkout/init", null)]
    public void ApiHostCannotBeRedirectedByCheckoutConfiguration(string url, string? expected)
        => Assert.Equal(expected, SePayVerificationService.ResolveEndpoint(url)?.Environment);

    [Theory]
    [InlineData("TX-123", "TX-123", "Matched")]
    [InlineData("TX-123", "TX-GUESS", "Mismatch")]
    [InlineData("\"transaction_id\":\"TX-123\",", "", "OrderMatched")]
    [InlineData("1500000.00", "1000.00", "Mismatch")]
    [InlineData("INV-123", "OTHER-INV", "Mismatch")]
    [InlineData("CAPTURED", "CANCELLED", "NotPaid")]
    public void GatewayCompareIsConservative(string oldValue, string newValue, string expected)
    {
        // Change only the remote transaction ID for the transaction-ID cases.
        var json = oldValue == "TX-123" ? Detail.Replace("\"transaction_id\":\"TX-123\"", $"\"transaction_id\":\"{newValue}\"") :
            Detail.Replace(oldValue, newValue);
        using var doc = JsonDocument.Parse(json);
        var result = SePayGatewayReviewPolicy.Compare(Fee(), Payment(), "Sandbox", "ORDER-123", doc.RootElement);
        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public void GatewayPaidDoesNotMarkLocalPendingFeePaid()
    {
        var fee = Fee(); fee.Status = "Pending"; fee.PaidAt = null; fee.FundsStatus = "NotReceived";
        var payment = Payment(); payment.Status = "Pending"; payment.TransactionId = null; payment.SePayOrderId = null;
        using var doc = JsonDocument.Parse(Detail);
        var result = SePayGatewayReviewPolicy.Compare(fee, payment, "Sandbox", "ORDER-123", doc.RootElement);
        Assert.Equal("NotRecorded", result.Status);
        Assert.Equal("Pending", fee.Status);
        Assert.Equal("Pending", payment.Status);
    }

    [Fact]
    public void EvidenceMigrationPrivateBlobAndEndpointRoles()
    {
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
          .UseMySql("Server=localhost;Database=offline_test;User Id=test;Password=test", new MySqlServerVersion(new Version(8,0,34))).Options);
        var entity = db.Model.FindEntityType(typeof(StudentPaymentEvidence))!;
        Assert.Equal("FeeId", entity.FindPrimaryKey()!.Properties.Single().Name);
        Assert.Equal("mediumblob", entity.FindProperty("Data")!.GetColumnType());
        Assert.Equal(DeleteBehavior.Restrict, entity.GetForeignKeys().Single().DeleteBehavior);
        var sql = db.GetService<IMigrator>().GenerateScript("20261219120000_AddFeeOperationAudit", "20261219130000_AddStudentPaymentEvidence");
        Assert.Contains("CREATE TABLE `StudentPaymentEvidences`", sql);
        Assert.DoesNotContain("`Data`", db.StudentPaymentEvidences.Select(e => new { e.FeeId, e.FileName, e.SizeBytes }).ToQueryString());
        Assert.Contains(typeof(StudentPaymentEvidenceController).GetCustomAttributes<AuthorizeAttribute>(), x => x.Roles == "Student");
        Assert.Contains(typeof(AdminStudentEvidenceController).GetCustomAttributes<AuthorizeAttribute>(), x => x.Roles == "Admin");
        Assert.Contains(typeof(SePayVerificationController).GetCustomAttributes<AuthorizeAttribute>(), x => x.Roles == "Admin");
    }
}
