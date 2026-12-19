using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;
using SchoolProject.ViewModels;
using SchoolProject.Web.Area.Admin.Controller;
using SchoolProject.Web.Reports;
using Xunit;

namespace SchoolProject.Tests;

public class SettlementStatementTests
{
    public static SettlementReviewViewModel Sample()
    {
        var at = new DateTime(2026, 12, 19, 14, 30, 0);
        var fee = new Fee { Id = 125, StudentId = 125, SubjectId = 3, SessionId = 1,
            Student = new Student { FirstName = "Nguyễn Văn", LastName = "An" },
            Subject = new Subject { Name = "Công nghệ phần mềm" },
            Session = new Session { Name = "Học kỳ 1" },
            TotalAmount = 1500000, Status = "Paid", FundsStatus = "Transferred", PaymentMethod = "SEPAY",
            TransactionId = "TX-123", PaidAt = at.AddMinutes(-30), TransferredAt = at };
        var vm = new FeeViewModel(fee) {
            SettlementCode = SettlementCodePolicy.Create(125, at), SettlementReference = "BANK-123",
            SettlementGatewayReference = "TX-123",
            AdminActions = new() { new("Settlement",125,null,"admin-01","admin.demo","Nguyễn Thị Bình",at) }
        };
        var snapshot = SettlementStatementSnapshot.Capture(vm, 1500000, 1500000, "2026-2027", "Matched",
            at.AddHours(-7));
        return new SettlementReviewViewModel { Fee = vm, RecordedAmount = 1500000,
            Evidence = new("Sao ke giao dich.pdf","application/pdf",1280,at),
            StatementSnapshotJson = JsonSerializer.Serialize(snapshot) };
    }

    [Fact]
    public void OnlyConfirmedEvidenceWithActorCanExport()
    {
        var r = Sample();
        Assert.NotNull(SettlementStatementPolicy.Build(r));
        r.Fee.AdminActions = new(); Assert.Null(SettlementStatementPolicy.Build(r));
        r = Sample(); r.Evidence = null; Assert.Null(SettlementStatementPolicy.Build(r));
        r = Sample(); r.Fee.SettlementCode = null; Assert.Null(SettlementStatementPolicy.Build(r));
        r = Sample(); r.StatementSnapshotJson = "{broken"; Assert.Null(SettlementStatementPolicy.Build(r));
        r = Sample(); r.Fee.TransferredAt = null; Assert.Null(SettlementStatementPolicy.Build(r));
    }

    [Fact]
    public void HistoricalSnapshotRemainsAfterRefundOrProfileEdits()
    {
        var r = Sample(); r.Fee.StudentName = "Changed"; r.Fee.TotalAmount = 1800000;
        r.Fee.FundsStatus = "Refunded"; r.Fee.Status = "Cancelled";
        r.Fee.RefundedAt = new DateTime(2026,12,20); r.RecordedAmount = null;
        var s = SettlementStatementPolicy.Build(r)!;
        Assert.Equal(1500000m, s.Snapshot.ActualAmount);
        Assert.Equal("Nguyễn Văn An", s.Snapshot.StudentName);
        Assert.Equal("Refunded", s.CurrentFundsStatus);
        r.StatementSnapshotJson = null; Assert.Null(SettlementStatementPolicy.Build(r));
        r = Sample(); r.StatementSnapshotJson = null;
        Assert.True(SettlementStatementPolicy.Build(r)!.LegacyExtract);
    }

    [Fact]
    public void PdfHasUnicodeFontAndA4Header()
    {
        var data = SettlementStatementPolicy.Build(Sample())!;
        var pdf = SettlementStatementPdf.Render(data, "TRƯỜNG ĐẠI HỌC (MINH HỌA)", null, new DateTime(2026,12,19,15,0,0));
        Assert.True(pdf.Length > 1000 && pdf.Length < 2 * 1024 * 1024);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(pdf, 0, 5));
        string ascii = System.Text.Encoding.ASCII.GetString(pdf);
        Assert.Contains("/MediaBox [0 0 595.28 841.89]", ascii);
        Assert.Contains("/ToUnicode", ascii);
        Assert.Equal("Một triệu năm trăm nghìn đồng", SettlementStatementPdf.AmountInWords(1500000));
        Assert.Equal("Một triệu không trăm lẻ năm đồng", SettlementStatementPdf.AmountInWords(1000005));
    }

    [Fact]
    public void EndpointAdminOnlyAndMigrationAdditive()
    {
        var role = typeof(FeeController).GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>().Single();
        Assert.Equal("Admin", role.Roles);
        var get = typeof(FeeController).GetMethod("SettlementStatement")!
            .GetCustomAttributes(typeof(HttpGetAttribute), true).Cast<HttpGetAttribute>().Single();
        Assert.Equal("{id:int}/settlement-statement", get.Template);
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySql("Server=localhost;Database=offline_test;User Id=test;Password=test",
                new MySqlServerVersion(new Version(8,0,34))).Options);
        string sql = db.GetService<IMigrator>().GenerateScript("20261219140000_AddSettlementCodeAndGatewayReference",
            "20261219150000_AddSettlementStatementSnapshot");
        Assert.Contains("StatementSnapshotJson", sql);
        Assert.DoesNotContain("DROP TABLE", sql);
    }
}
