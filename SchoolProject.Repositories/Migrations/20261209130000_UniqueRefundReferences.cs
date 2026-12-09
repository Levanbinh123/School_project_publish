using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace SchoolProject.Repositories.Migrations;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209130000_UniqueRefundReferences")]
public class UniqueRefundReferences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(name: "RefundTransactionNo", table: "VnPayPayments", type: "varchar(100)", maxLength: 100, nullable: true, oldClrType: typeof(string), oldType: "longtext", oldNullable: true);
        migrationBuilder.CreateIndex(name: "IX_sepaypayment_RefundTransactionNo", table: "sepaypayment", column: "RefundTransactionNo", unique: true);
        migrationBuilder.CreateIndex(name: "IX_VnPayPayments_RefundTransactionNo", table: "VnPayPayments", column: "RefundTransactionNo", unique: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_sepaypayment_RefundTransactionNo", table: "sepaypayment");
        migrationBuilder.DropIndex(name: "IX_VnPayPayments_RefundTransactionNo", table: "VnPayPayments");
        migrationBuilder.AlterColumn<string>(name: "RefundTransactionNo", table: "VnPayPayments", type: "longtext", nullable: true, oldClrType: typeof(string), oldType: "varchar(100)", oldMaxLength: 100, oldNullable: true);
    }
}
