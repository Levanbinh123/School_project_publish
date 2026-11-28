
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolProject.Repositories.Migrations
{
    public partial class RemoveAcademicYearStringFromSession : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // TiDB Cloud hiện không có cột AcademicYear
            // trong bảng YearlySessions nên không cần xóa cột.
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Không thực hiện thay đổi khi rollback.
        }
    }
}