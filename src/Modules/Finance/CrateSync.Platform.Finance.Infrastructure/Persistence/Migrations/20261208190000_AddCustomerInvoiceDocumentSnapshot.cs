using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Migrations;

public partial class AddCustomerInvoiceDocumentSnapshot : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DocumentSnapshotJson",
            schema: "finance",
            table: "CustomerInvoices",
            type: "nvarchar(max)",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DocumentSnapshotJson",
            schema: "finance",
            table: "CustomerInvoices");
    }
}
