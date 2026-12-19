using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261219110000_AddFeeSettlementEvidence")]
public class AddFeeSettlementEvidence : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("FeeSettlementEvidences", t => new
        {
            FeeId = t.Column<int>(type: "int", nullable: false),
            FileName = t.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
            ContentType = t.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
            SizeBytes = t.Column<int>(type: "int", nullable: false),
            Data = t.Column<byte[]>(type: "mediumblob", nullable: false),
            CreatedAt = t.Column<DateTime>(type: "datetime(6)", nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_FeeSettlementEvidences", x => x.FeeId);
            t.ForeignKey("FK_FeeSettlementEvidences_Fees_FeeId", x => x.FeeId, "Fees", "Id",
                onDelete: ReferentialAction.Restrict);
        });
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("FeeSettlementEvidences");
}
