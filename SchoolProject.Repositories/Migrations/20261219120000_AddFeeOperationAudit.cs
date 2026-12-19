using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261219120000_AddFeeOperationAudit")]
public class AddFeeOperationAudit : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<int>("FeeId", "AuditLogs", type: "int", nullable: true);
        m.AddColumn<string>("FeeOperation", "AuditLogs", type: "varchar(32)", maxLength: 32, nullable: true);
        m.AddColumn<int>("PaymentId", "AuditLogs", type: "int", nullable: true);
        m.AddColumn<string>("ActorName", "AuditLogs", type: "longtext", nullable: true);
        m.AddColumn<string>("ActorUserName", "AuditLogs", type: "varchar(256)", maxLength: 256, nullable: true);
        m.CreateIndex("IX_AuditLogs_FeeId_FeeOperation_PaymentId", "AuditLogs",
            new[] { "FeeId", "FeeOperation", "PaymentId" });
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropIndex("IX_AuditLogs_FeeId_FeeOperation_PaymentId", "AuditLogs");
        m.DropColumn("FeeId", "AuditLogs");
        m.DropColumn("FeeOperation", "AuditLogs");
        m.DropColumn("PaymentId", "AuditLogs");
        m.DropColumn("ActorName", "AuditLogs");
        m.DropColumn("ActorUserName", "AuditLogs");
    }
}
