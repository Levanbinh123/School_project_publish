using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace SchoolProject.Repositories.Migrations;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209100000_AddGraduationPolicy")]
public class AddGraduationPolicy : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(name: "MinimumGraduationGpa", table: "Majors", type: "double", nullable: true);
        migrationBuilder.AddColumn<bool>(name: "IsRequired", table: "MajorSubjects", type: "tinyint(1)", nullable: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "MinimumGraduationGpa", table: "Majors");
        migrationBuilder.DropColumn(name: "IsRequired", table: "MajorSubjects");
    }
}
