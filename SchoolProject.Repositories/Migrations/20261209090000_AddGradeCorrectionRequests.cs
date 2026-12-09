using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;
using SchoolProject.Repositories;
namespace SchoolProject.Repositories.Migrations;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209090000_AddGradeCorrectionRequests")]
public partial class AddGradeCorrectionRequests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "GradeCorrectionRequests", columns: table => new
        {
            Id = table.Column<int>(type: "int", nullable: false) .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
            StudentScoreId = table.Column<int>(type: "int", nullable: false),
            ClassSessionId = table.Column<int>(type: "int", nullable: false),
            RequestedBy = table.Column<string>(type: "varchar(450)", maxLength: 450, nullable: false),
            Reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false),
            OldAttendance = table.Column<double>(type: "double", nullable: false),
            OldQuiz = table.Column<double>(type: "double", nullable: false),
            OldMidterm = table.Column<double>(type: "double", nullable: false),
            OldFinal = table.Column<double>(type: "double", nullable: false),
            ReviewedBy = table.Column<string>(type: "varchar(450)", maxLength: 450, nullable: true),
            ReviewReason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
            ReviewedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
            ApprovedTotal = table.Column<double>(type: "double", nullable: true),
            OldTotal = table.Column<double>(type: "double", nullable: false),
            ProposedAttendance = table.Column<double>(type: "double", nullable: false),
            ProposedQuiz = table.Column<double>(type: "double", nullable: false),
            ProposedMidterm = table.Column<double>(type: "double", nullable: false),
            ProposedFinal = table.Column<double>(type: "double", nullable: false),
            Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
            CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
        }, constraints: table => table.PrimaryKey("PK_GradeCorrectionRequests", x => x.Id));
        migrationBuilder.CreateIndex(name: "IX_GradeCorrectionRequests_ClassSessionId_Status", table: "GradeCorrectionRequests", columns: new[] { "ClassSessionId", "Status" });
        migrationBuilder.CreateIndex(name: "IX_GradeCorrectionRequests_StudentScoreId_Status", table: "GradeCorrectionRequests", columns: new[] { "StudentScoreId", "Status" });
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("GradeCorrectionRequests");
}
