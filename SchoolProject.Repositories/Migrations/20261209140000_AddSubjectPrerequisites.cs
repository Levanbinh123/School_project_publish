using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace SchoolProject.Repositories.Migrations;
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261209140000_AddSubjectPrerequisites")]
public class AddSubjectPrerequisites : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.CreateTable(name: "SubjectPrerequisites", columns: t => new {
            SubjectId = t.Column<int>(type: "int", nullable: false),
            RequiredSubjectId = t.Column<int>(type: "int", nullable: false)
        }, constraints: t => {
            t.PrimaryKey("PK_SubjectPrerequisites", x => new { x.SubjectId, x.RequiredSubjectId });
            t.ForeignKey("FK_SubjectPrerequisites_Subjects_SubjectId", x => x.SubjectId, "Subjects", "Id", onDelete: ReferentialAction.Restrict);
            t.ForeignKey("FK_SubjectPrerequisites_Subjects_RequiredSubjectId", x => x.RequiredSubjectId, "Subjects", "Id", onDelete: ReferentialAction.Restrict);
        });
        m.CreateIndex("IX_SubjectPrerequisites_RequiredSubjectId", "SubjectPrerequisites", "RequiredSubjectId");
    }
    protected override void Down(MigrationBuilder m) => m.DropTable("SubjectPrerequisites");
}
