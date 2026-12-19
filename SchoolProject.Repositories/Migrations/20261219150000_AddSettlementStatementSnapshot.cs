using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261219150000_AddSettlementStatementSnapshot")]
public class AddSettlementStatementSnapshot : Migration
{
    protected override void Up(MigrationBuilder m) =>
        m.AddColumn<string>("StatementSnapshotJson", "FeeSettlementEvidences", type: "longtext", nullable: true);

    protected override void Down(MigrationBuilder m) =>
        m.DropColumn("StatementSnapshotJson", "FeeSettlementEvidences");
}
