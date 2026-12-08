using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Migrations;

public partial class AddFinanceSettingsAndSequences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DocumentNumber",
            schema: "finance",
            table: "CustomerCreditNotes",
            type: "nvarchar(80)",
            maxLength: 80,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "TenantFinanceSettings",
            schema: "finance",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DefaultPaymentTermsDays = table.Column<int>(type: "int", nullable: true),
                SequentialInvoices = table.Column<bool>(type: "bit", nullable: false),
                SequentialCreditNotes = table.Column<bool>(type: "bit", nullable: false),
                InvoicePrefix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                CreditNotePrefix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                NumberFormat = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                DefaultTaxRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                TaxInclusivePricing = table.Column<bool>(type: "bit", nullable: false),
                BankDetails = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                PaymentInstructions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                InvoiceFooter = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_TenantFinanceSettings", x => x.TenantId));

        migrationBuilder.CreateTable(
            name: "DocumentSequences",
            schema: "finance",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DocumentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                LastNumber = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_DocumentSequences", x => new { x.TenantId, x.DocumentType }));
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "DocumentNumber", schema: "finance", table: "CustomerCreditNotes");
        migrationBuilder.DropTable(name: "DocumentSequences", schema: "finance");
        migrationBuilder.DropTable(name: "TenantFinanceSettings", schema: "finance");
    }
}
