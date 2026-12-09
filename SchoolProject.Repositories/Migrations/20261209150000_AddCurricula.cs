using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;
namespace SchoolProject.Repositories.Migrations;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209150000_AddCurricula")]
public class AddCurricula : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable("Curricula", t => new {
            Id = t.Column<int>(type: "int", nullable: false).Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
            MajorId = t.Column<int>(type: "int", nullable: false),
            Version = t.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
            RequiredCredits = t.Column<int>(type: "int", nullable: false),
            MinimumGraduationGpa = t.Column<double>(type: "double", nullable: false),
            IsPublished = t.Column<bool>(type: "tinyint(1)", nullable: false),
            IsArchived = t.Column<bool>(type: "tinyint(1)", nullable: false)
        }, constraints: t => {
            t.PrimaryKey("PK_Curricula", x => x.Id);
            t.ForeignKey("FK_Curricula_Majors_MajorId", x => x.MajorId, "Majors", "Id", onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_Curricula_MajorId_Version", "Curricula", new[] { "MajorId", "Version" }, unique: true);
        m.CreateTable("CurriculumSubjects", t => new {
            CurriculumId = t.Column<int>(type: "int", nullable: false),
            SubjectId = t.Column<int>(type: "int", nullable: false),
            Credits = t.Column<int>(type: "int", nullable: false),
            YearLevel = t.Column<int>(type: "int", nullable: false),
            IsRequired = t.Column<bool>(type: "tinyint(1)", nullable: false)
        }, constraints: t => {
            t.PrimaryKey("PK_CurriculumSubjects", x => new { x.CurriculumId, x.SubjectId });
            t.ForeignKey("FK_CurriculumSubjects_Curricula_CurriculumId", x => x.CurriculumId, "Curricula", "Id", onDelete: ReferentialAction.Cascade);
            t.ForeignKey("FK_CurriculumSubjects_Subjects_SubjectId", x => x.SubjectId, "Subjects", "Id", onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_CurriculumSubjects_SubjectId", "CurriculumSubjects", "SubjectId");
    }
    protected override void Down(MigrationBuilder m) { m.DropTable("CurriculumSubjects"); m.DropTable("Curricula"); }
}
