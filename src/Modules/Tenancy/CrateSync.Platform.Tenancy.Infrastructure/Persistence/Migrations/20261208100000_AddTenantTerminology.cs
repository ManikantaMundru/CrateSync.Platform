using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence.Migrations;

public partial class AddTenantTerminology : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TerminologyJson",
            schema: "tenancy",
            table: "TenantSettings",
            type: "nvarchar(max)",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TerminologyJson",
            schema: "tenancy",
            table: "TenantSettings");
    }
}
