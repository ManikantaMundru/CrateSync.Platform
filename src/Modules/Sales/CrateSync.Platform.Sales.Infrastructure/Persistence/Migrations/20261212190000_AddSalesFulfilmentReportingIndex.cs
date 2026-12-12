using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Sales.Infrastructure.Persistence.Migrations;

public partial class AddSalesFulfilmentReportingIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_SalesOrders_TenantId_Status_FulfilledAtUtc",
            schema: "sales",
            table: "SalesOrders",
            columns: new[] { "TenantId", "Status", "FulfilledAtUtc" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_SalesOrders_TenantId_Status_FulfilledAtUtc",
            schema: "sales",
            table: "SalesOrders");
    }
}
