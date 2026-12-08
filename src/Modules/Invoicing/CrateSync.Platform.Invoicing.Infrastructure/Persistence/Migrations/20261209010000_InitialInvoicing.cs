using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Invoicing.Infrastructure.Persistence.Migrations;

public partial class InitialInvoicing : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "invoicing");

        migrationBuilder.CreateTable(
            name: "CustomerInvoices",
            schema: "invoicing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SalesOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InvoiceNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                IssuedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Status = table.Column<int>(type: "int", nullable: false),
                VoidAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                DocumentSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_CustomerInvoices", x => x.Id));

        migrationBuilder.CreateTable(
            name: "CustomerInvoiceLines",
            schema: "invoicing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CustomerInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductVarietyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                PackSize = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerInvoiceLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_CustomerInvoiceLines_CustomerInvoices_CustomerInvoiceId",
                    column: x => x.CustomerInvoiceId,
                    principalSchema: "invoicing",
                    principalTable: "CustomerInvoices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CustomerInvoiceLines_CustomerInvoiceId",
            schema: "invoicing", table: "CustomerInvoiceLines", column: "CustomerInvoiceId");
        migrationBuilder.CreateIndex(
            name: "IX_CustomerInvoices_TenantId_CustomerId",
            schema: "invoicing", table: "CustomerInvoices", columns: new[] { "TenantId", "CustomerId" });
        migrationBuilder.CreateIndex(
            name: "IX_CustomerInvoices_TenantId_InvoiceNumber",
            schema: "invoicing", table: "CustomerInvoices", columns: new[] { "TenantId", "InvoiceNumber" }, unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_CustomerInvoices_TenantId_SalesOrderId",
            schema: "invoicing", table: "CustomerInvoices", columns: new[] { "TenantId", "SalesOrderId" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "CustomerInvoiceLines", schema: "invoicing");
        migrationBuilder.DropTable(name: "CustomerInvoices", schema: "invoicing");
    }
}
