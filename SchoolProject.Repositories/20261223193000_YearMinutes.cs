using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261223193000_YearMinutes")]
public sealed class YearMinutes : Migration
{
    protected override void Up(MigrationBuilder m) => m.Sql("""
        CREATE TABLE `AcademicYearMinutes` (
          `YearId` int NOT NULL PRIMARY KEY,
          `PdfData` longblob NOT NULL,
          CONSTRAINT `FK_Minutes_Year` FOREIGN KEY (`YearId`) REFERENCES `AcademicYears`(`Id`) ON DELETE RESTRICT
        )
        """);
    protected override void Down(MigrationBuilder m) => m.DropTable("AcademicYearMinutes");
}
