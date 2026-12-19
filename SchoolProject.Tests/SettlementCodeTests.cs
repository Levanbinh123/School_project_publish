using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;
using SchoolProject.ViewModels;
using Xunit;

namespace SchoolProject.Tests;

public class SettlementCodeTests
{
    private static Fee Fee() => new() { Id = 125, Status = "Paid", PaymentMethod = "SEPAY",
        TotalAmount = 1500000, TransactionId = "TX-123" };

    private static SePayVerificationViewModel Verified() => new() {
        FeeId = 125, PaymentId = 2, Status = "Matched", LocalStatus = "Paid",
        LocalTransactionReference = "TX-123", RemoteTransactionReference = "TX-123",
        LocalAmount = 1500000, FeeAmount = 1500000, RemoteOrderAmount = 1500000,
        RemoteTransactionAmount = 1500000, RemoteCurrency = "VND",
        RemoteOrderStatus = "CAPTURED", RemoteTransactionStatus = "APPROVED"
    };

    [Fact]
    public void CodesAreIndependentOfCultureAndUniqueForDifferentFees()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            var date = new DateTime(2026, 12, 19, 23, 59, 59);
            Assert.Equal("DS-20261219-000125", SettlementCodePolicy.Create(125, date));
            Assert.NotEqual(SettlementCodePolicy.Create(125, date), SettlementCodePolicy.Create(126, date));
            Assert.Equal("DS-20261219-2147483647", SettlementCodePolicy.Create(int.MaxValue, date));
            Assert.Throws<ArgumentOutOfRangeException>(() => SettlementCodePolicy.Create(0, date));
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    [Fact]
    public void AutomaticReferenceRequiresFreshExactGatewayMatch()
    {
        var fee = Fee();
        var match = Verified();
        Assert.Equal("TX-123", SettlementCodePolicy.VerifiedGatewayReference(fee, match));
        Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(fee, null));
        Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(fee, match with { Status = "OrderMatched" }));
        Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(fee, match with { Status = "Unavailable" }));
        Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(fee, match with { RemoteTransactionReference = null }));
        Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(fee, match with { RemoteTransactionReference = "OTHER" }));
        Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(fee, match with { FeeId = 126 }));
        Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(fee, match with { RemoteTransactionAmount = 1000 }));
        fee.PaymentMethod = "CASH";
        Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(fee, match));
    }

    [Fact]
    public void CashReferenceRemainsRequiredAndConfirmationDtoDoesNotAcceptCode()
    {
        var cash = new ConfirmCashFeeViewModel { Amount = 1000 };
        Assert.False(Validator.TryValidateObject(cash, new ValidationContext(cash), null, true));
        var settlement = new ConfirmSettlementViewModel { Amount = 1000 };
        Assert.True(Validator.TryValidateObject(settlement, new ValidationContext(settlement), null, true));
        Assert.Null(typeof(ConfirmSettlementViewModel).GetProperty("SettlementCode"));
        Assert.Null(typeof(ConfirmSettlementViewModel).GetProperty("SettlementGatewayReference"));
    }

    [Fact]
    public void SettlementFieldsStayDistinctAndMigrationIsAdditive()
    {
        var fee = Fee();
        fee.SettlementCode = "DS-20261219-000125";
        fee.SettlementReference = "BANK-123";
        fee.SettlementGatewayReference = "TX-123";
        // Student DTO constructor does not include admin-only settlement references.
        var json = JsonSerializer.Serialize(new FeeViewModel(fee));
        Assert.DoesNotContain("DS-20261219", json);
        Assert.DoesNotContain("BANK-123", json);
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySql("Server=localhost;Database=offline_test;User Id=test;Password=test",
                new MySqlServerVersion(new Version(8, 0, 34))).Options);
        var entity = db.Model.FindEntityType(typeof(Fee))!;
        Assert.True(entity.FindProperty("SettlementCode")!.IsNullable);
        Assert.True(entity.GetIndexes().Any(i => i.IsUnique &&
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "SettlementCode" })));
        var sql = db.GetService<IMigrator>().GenerateScript(
            "20261219130000_AddStudentPaymentEvidence", "20261219140000_AddSettlementCodeAndGatewayReference");
        Assert.Contains("SettlementGatewayReference", sql);
        Assert.Contains("CREATE UNIQUE INDEX `IX_Fees_SettlementCode`", sql);
        Assert.DoesNotContain("DROP TABLE", sql);
    }
}
