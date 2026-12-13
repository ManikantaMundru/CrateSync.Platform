using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Reports.Infrastructure.Persistence.Migrations;

public partial class AddReportSchedules : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Schedules", schema: "reports",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ReportId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                LocalMinute = table.Column<int>(type: "int", nullable: false),
                Enabled = table.Column<bool>(type: "bit", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            }, constraints: table => table.PrimaryKey("PK_Schedules", x => x.Id));
        migrationBuilder.CreateTable(
            name: "Deliveries", schema: "reports",
            columns: table => new
            {
                ScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LocalDate = table.Column<DateOnly>(type: "date", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            }, constraints: table => table.PrimaryKey("PK_Deliveries", x => new { x.ScheduleId, x.LocalDate }));
        migrationBuilder.CreateIndex(name: "IX_Schedules_TenantId_Enabled", schema: "reports", table: "Schedules",
            columns: new[] { "TenantId", "Enabled" });
        migrationBuilder.CreateIndex(name: "IX_Deliveries_TenantId_LocalDate", schema: "reports", table: "Deliveries",
            columns: new[] { "TenantId", "LocalDate" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM reports.Deliveries) OR EXISTS (SELECT 1 FROM reports.Schedules) THROW 50001, 'Report schedule data exists.', 1;");
        migrationBuilder.DropTable(name: "Deliveries", schema: "reports");
        migrationBuilder.DropTable(name: "Schedules", schema: "reports");
    }
}
