using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261219091000_AddFeeSettlementReference")]
public class AddFeeSettlementReference : Migration
{
    protected override void Up(MigrationBuilder m)
        => m.AddColumn<string>("SettlementReference", "Fees", type: "varchar(80)", maxLength: 80, nullable: true);
    protected override void Down(MigrationBuilder m)
        => m.DropColumn("SettlementReference", "Fees");
}
