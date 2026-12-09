using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;
namespace SchoolProject.Repositories.Migrations;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209110000_AddGraduationRecords")]
public class AddGraduationRecords : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "GraduationRecords", columns: table => new
        {
            Id = table.Column<int>(type: "int", nullable: false).Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
            StudentId = table.Column<int>(type: "int", nullable: false),
            MajorId = table.Column<int>(type: "int", nullable: false),
            RequiredCredits = table.Column<int>(type: "int", nullable: false),
            PassedCredits = table.Column<int>(type: "int", nullable: false),
            CurriculumPassedCredits = table.Column<int>(type: "int", nullable: false),
            Gpa = table.Column<double>(type: "double", nullable: false),
            MinimumGpa = table.Column<double>(type: "double", nullable: false),
            ApprovedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
            ApprovedBy = table.Column<string>(type: "varchar(450)", maxLength: 450, nullable: false),
            Reason = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false),
            ReviewJson = table.Column<string>(type: "longtext", nullable: false),
        }, constraints: table => table.PrimaryKey("PK_GraduationRecords", x => x.Id));
        migrationBuilder.CreateIndex(name: "IX_GraduationRecords_StudentId", table: "GraduationRecords", column: "StudentId", unique: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("GraduationRecords");
}
