using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Migrations;

public partial class AddCustomerRefunds : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CustomerRefunds",
            schema: "finance",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CustomerInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Method = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                RecordedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RefundedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomerRefunds", row => row.Id);
                table.ForeignKey("FK_CustomerRefunds_CustomerInvoices_CustomerInvoiceId",
                    row => row.CustomerInvoiceId, principalSchema: "finance",
                    principalTable: "CustomerInvoices", principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_CustomerRefunds_CustomerInvoiceId_Reference",
            "CustomerRefunds", new[] { "CustomerInvoiceId", "Reference" }, schema: "finance", unique: true);
        migrationBuilder.CreateIndex("IX_CustomerRefunds_RefundedAtUtc",
            "CustomerRefunds", "RefundedAtUtc", schema: "finance");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM finance.CustomerRefunds)
                THROW 51002, 'Cannot remove recorded customer refunds.', 1;
            """);
        migrationBuilder.DropTable("CustomerRefunds", "finance");
    }
}
