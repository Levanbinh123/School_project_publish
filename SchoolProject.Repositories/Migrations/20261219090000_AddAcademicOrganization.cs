using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;
namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261219090000_AddAcademicOrganization")]
public class AddAcademicOrganization : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("Faculties", t => new {
            Id = t.Column<int>(type: "int", nullable: false).Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
            Name = t.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
        }, constraints: t => t.PrimaryKey("PK_Faculties", x => x.Id));
        m.CreateIndex("IX_Faculties_Name", "Faculties", "Name", unique: true);
        m.CreateTable("Departments", t => new {
            Id = t.Column<int>(type: "int", nullable: false).Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
            Name = t.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
            FacultyId = t.Column<int>(type: "int", nullable: false)
        }, constraints: t => {
            t.PrimaryKey("PK_Departments", x => x.Id);
            t.ForeignKey("FK_Departments_Faculties_FacultyId", x => x.FacultyId, "Faculties", "Id", onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_Departments_FacultyId_Name", "Departments", new[] { "FacultyId", "Name" }, unique: true);
        m.AddColumn<int>("FacultyId", "Majors", type: "int", nullable: true);
        m.CreateIndex("IX_Majors_FacultyId", "Majors", "FacultyId");
        m.AddForeignKey("FK_Majors_Faculties_FacultyId", "Majors", "FacultyId", "Faculties", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
        m.AddColumn<int>("DepartmentId", "Teachers", type: "int", nullable: true);
        m.CreateIndex("IX_Teachers_DepartmentId", "Teachers", "DepartmentId");
        m.AddForeignKey("FK_Teachers_Departments_DepartmentId", "Teachers", "DepartmentId", "Departments", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropForeignKey("FK_Teachers_Departments_DepartmentId", "Teachers");
        m.DropForeignKey("FK_Majors_Faculties_FacultyId", "Majors");
        m.DropIndex("IX_Teachers_DepartmentId", "Teachers");
        m.DropIndex("IX_Majors_FacultyId", "Majors");
        m.DropColumn("DepartmentId", "Teachers");
        m.DropColumn("FacultyId", "Majors");
        m.DropTable("Departments");
        m.DropTable("Faculties");
    }
}
