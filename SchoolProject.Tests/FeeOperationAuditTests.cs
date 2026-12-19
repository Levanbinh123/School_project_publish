using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;
using SchoolProject.ViewModels;
using SchoolProject.Web.Area.Admin.Controller;
using Xunit;

namespace SchoolProject.Tests;

public class FeeOperationAuditTests
{
    [Fact]
    public void ActorIdentityUsesSnapshotAndPreservesAccountId()
    {
        var action = new FeeOperationViewModel(FeeOperationAudit.Settlement, 10, null,
            "admin-id", "admin-a", "Admin A", new DateTime(2026, 12, 19));
        Assert.Equal("Admin A (admin-a)", action.ActorLabel);
        Assert.Equal("admin-id", action.UserId);
        Assert.Equal("admin-id", (action with { FullName = null, UserName = null }).ActorLabel);
    }

    [Fact]
    public void StudentFeeContractDoesNotSerializeAdminAudit()
    {
        var json = JsonSerializer.Serialize(new FeeViewModel(new Fee()));
        Assert.DoesNotContain("AdminActions", json);
    }

    [Theory]
    [InlineData("Student")]
    [InlineData("Teacher")]
    [InlineData("Admin")] // An unauthenticated principal with a role claim is not enough.
    public async Task NoUntrustedActorCanRecordFinancialAction(string role)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.Role, role), new Claim(ClaimTypes.NameIdentifier, "fake") },
            role == "Admin" ? null : "test"));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
        var service = new AuditService(null!, accessor, NullLogger<AuditService>.Instance);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RecordFeeOperationAsync(1, FeeOperationAudit.Settlement, null, "test"));
    }

    [Fact]
    public void MigrationIsAdditiveAndOldLogsRemainValid()
    {
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySql("Server=localhost;Database=offline_test;User Id=test;Password=test",
                new MySqlServerVersion(new Version(8, 0, 34))).Options);
        var audit = db.Model.FindEntityType(typeof(AuditLog))!;
        Assert.True(audit.FindProperty(nameof(AuditLog.FeeId))!.IsNullable);
        Assert.True(audit.FindProperty(nameof(AuditLog.FeeOperation))!.IsNullable);
        Assert.Contains(audit.GetIndexes(), ix =>
            ix.Properties.Select(p => p.Name).SequenceEqual(new[] { "FeeId", "FeeOperation", "PaymentId" }));
        var sql = db.GetService<IMigrator>().GenerateScript(
            "20261219110000_AddFeeSettlementEvidence", "20261219120000_AddFeeOperationAudit");
        Assert.Contains("ALTER TABLE `AuditLogs` ADD", sql);
        Assert.Contains("IX_AuditLogs_FeeId_FeeOperation_PaymentId", sql);
        Assert.DoesNotContain("DROP TABLE", sql);
        Assert.Contains("WHERE", db.AuditLogs.Where(a => a.FeeId == 1 && a.FeeOperation == FeeOperationAudit.Settlement)
            .Select(x => new FeeOperationViewModel(x.FeeOperation!, x.FeeId!.Value, x.PaymentId,
                x.UserId, x.ActorUserName, x.ActorName, x.CreatedAt)).ToQueryString());
    }

    [Fact]
    public void FeeRefundAndAuditControllersRequireAdmin()
    {
        foreach (var type in new[] { typeof(FeeController), typeof(RefundController), typeof(AuditLogsController) })
            Assert.Contains(type.GetCustomAttributes<AuthorizeAttribute>(), a => a.Roles == "Admin");
    }
}
