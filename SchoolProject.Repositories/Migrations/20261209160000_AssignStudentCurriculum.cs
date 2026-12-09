using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace SchoolProject.Repositories.Migrations;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209160000_AssignStudentCurriculum")]
public class AssignStudentCurriculum : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<int>("CurriculumId", "Students", type: "int", nullable: true);
        m.CreateIndex("IX_Students_CurriculumId", "Students", "CurriculumId");
        m.AddForeignKey("FK_Students_Curricula_CurriculumId", "Students", "CurriculumId", "Curricula", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropForeignKey("FK_Students_Curricula_CurriculumId", "Students");
        m.DropIndex("IX_Students_CurriculumId", "Students");
        m.DropColumn("CurriculumId", "Students");
    }
}
