using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261219130000_AddStudentPaymentEvidence")]
public class AddStudentPaymentEvidence : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("StudentPaymentEvidences", t => new
        {
            FeeId = t.Column<int>(type: "int", nullable: false),
            FileName = t.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
            ContentType = t.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
            SizeBytes = t.Column<int>(type: "int", nullable: false),
            Data = t.Column<byte[]>(type: "mediumblob", nullable: false),
            UploadedAt = t.Column<DateTime>(type: "datetime(6)", nullable: false),
            UploadedByUserId = t.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
        }, constraints: t =>
        {
            t.PrimaryKey("PK_StudentPaymentEvidences", x => x.FeeId);
            t.ForeignKey("FK_StudentPaymentEvidences_Fees_FeeId", x => x.FeeId, "Fees", "Id",
                onDelete: ReferentialAction.Restrict);
        });
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("StudentPaymentEvidences");
}
