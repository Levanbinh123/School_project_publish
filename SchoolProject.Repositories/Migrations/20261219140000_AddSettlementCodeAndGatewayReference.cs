using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261219140000_AddSettlementCodeAndGatewayReference")]
public class AddSettlementCodeAndGatewayReference : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        // Legacy rows stay NULL, no retrospective certificate is fabricated.
        m.AddColumn<string>("SettlementCode", "Fees", type: "varchar(32)", maxLength: 32, nullable: true);
        m.AddColumn<string>("SettlementGatewayReference", "Fees", type: "varchar(200)", maxLength: 200, nullable: true);
        m.CreateIndex("IX_Fees_SettlementCode", "Fees", "SettlementCode", unique: true);
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropIndex("IX_Fees_SettlementCode", "Fees");
        m.DropColumn("SettlementCode", "Fees");
        m.DropColumn("SettlementGatewayReference", "Fees");
    }
}
