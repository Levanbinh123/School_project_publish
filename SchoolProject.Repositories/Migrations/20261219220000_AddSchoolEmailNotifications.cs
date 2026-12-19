using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SchoolProject.Repositories.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261219220000_AddSchoolEmailNotifications")]
public sealed class AddSchoolEmailNotifications : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<string>("CancellationReason", "ClassSessions", type: "varchar(500)", maxLength: 500, nullable: true);
        m.AddColumn<DateTime>("CancelledAtUtc", "ClassSessions", type: "datetime(6)", nullable: true);
        m.AddColumn<string>("CancelledByUserId", "ClassSessions", type: "varchar(255)", maxLength: 255, nullable: true);
        m.AddColumn<string>("CancelledByName", "ClassSessions", type: "varchar(256)", maxLength: 256, nullable: true);
        m.CreateTable(
            name: "SchoolEmailNotifications",
            columns: t => new
            {
                Id = t.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                EventKey = t.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false),
                EventType = t.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                ClassSessionId = t.Column<int>(type: "int", nullable: true),
                FeeId = t.Column<int>(type: "int", nullable: true),
                RecipientKind = t.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false),
                RecipientId = t.Column<int>(type: "int", nullable: false),
                RecipientUserId = t.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                RecipientName = t.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false),
                RecipientEmail = t.Column<string>(type: "varchar(254)", maxLength: 254, nullable: true),
                Subject = t.Column<string>(type: "varchar(220)", maxLength: 220, nullable: false),
                Body = t.Column<string>(type: "longtext", nullable: false),
                Status = t.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                Attempts = t.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = t.Column<DateTime>(type: "datetime(6)", nullable: false),
                LastAttemptAtUtc = t.Column<DateTime>(type: "datetime(6)", nullable: true),
                SentAtUtc = t.Column<DateTime>(type: "datetime(6)", nullable: true),
                ProviderId = t.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                Error = t.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
            },
            constraints: t => t.PrimaryKey("PK_SchoolEmailNotifications", x => x.Id))
            .Annotation("MySql:CharSet", "utf8mb4");

        m.CreateIndex("IX_SchoolEmailNotifications_EventKey", "SchoolEmailNotifications", "EventKey", unique: true);
        m.CreateIndex("IX_SchoolEmailNotifications_Status_CreatedAtUtc", "SchoolEmailNotifications", new[] { "Status", "CreatedAtUtc" });
        m.CreateIndex("IX_SchoolEmailNotifications_ClassSessionId", "SchoolEmailNotifications", "ClassSessionId");
        m.CreateIndex("IX_SchoolEmailNotifications_EventType_CreatedAtUtc", "SchoolEmailNotifications", new[] { "EventType", "CreatedAtUtc" });
    }

    protected override void Down(MigrationBuilder m)
    {
        m.DropTable("SchoolEmailNotifications");
        m.DropColumn("CancellationReason", "ClassSessions");
        m.DropColumn("CancelledAtUtc", "ClassSessions");
        m.DropColumn("CancelledByUserId", "ClassSessions");
        m.DropColumn("CancelledByName", "ClassSessions");
    }
}
