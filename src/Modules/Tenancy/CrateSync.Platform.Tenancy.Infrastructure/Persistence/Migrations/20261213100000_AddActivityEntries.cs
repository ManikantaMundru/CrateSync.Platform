using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence.Migrations;

public partial class AddActivityEntries : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ActivityEntries",
            schema: "tenancy",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Operation = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Method = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                StatusCode = table.Column<int>(type: "int", nullable: false),
                CorrelationId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_ActivityEntries", entry => entry.Id));

        migrationBuilder.CreateIndex(
            name: "IX_ActivityEntries_TenantId_OccurredAtUtc_Id",
            schema: "tenancy",
            table: "ActivityEntries",
            columns: new[] { "TenantId", "OccurredAtUtc", "Id" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ActivityEntries", schema: "tenancy");
    }
}
