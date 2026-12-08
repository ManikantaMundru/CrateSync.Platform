using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Invoicing.Infrastructure.Persistence.Migrations;

public partial class MigrateCommercialInvoices : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "InvoiceSequences",
            schema: "invoicing",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LastNumber = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_InvoiceSequences", row => row.TenantId));

        // Deployment requires all old API instances stopped and the Finance migrations applied.
        // A nonempty target indicates an unexpected prior write; fail rather than overwrite.
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM invoicing.CustomerInvoices)
                OR EXISTS (SELECT 1 FROM invoicing.CustomerInvoiceLines)
                THROW 51000, 'Invoicing target must be empty before migration.', 1;

            INSERT INTO invoicing.CustomerInvoices
                (Id, TenantId, CustomerId, SalesOrderId, InvoiceNumber, Currency,
                 IssuedAtUtc, DueAtUtc, Status, VoidAtUtc, DocumentSnapshotJson)
            SELECT Id, TenantId, CustomerId, SalesOrderId, InvoiceNumber, Currency,
                InvoiceDateUtc, DueAtUtc, CASE WHEN Status = 4 THEN 2 ELSE 1 END,
                VoidAtUtc, DocumentSnapshotJson
            FROM finance.CustomerInvoices;

            INSERT INTO invoicing.CustomerInvoiceLines
                (Id, CustomerInvoiceId, ProductVarietyId, Quantity, PackSize, UnitPrice)
            SELECT Id, CustomerInvoiceId, ProductVarietyId, Quantity, PackSize, UnitPrice
            FROM finance.CustomerInvoiceLines;

            INSERT INTO invoicing.InvoiceSequences (TenantId, LastNumber)
            SELECT TenantId, LastNumber FROM finance.DocumentSequences
            WHERE DocumentType = 'Invoice';

            IF (SELECT COUNT_BIG(*) FROM invoicing.CustomerInvoices) <>
                (SELECT COUNT_BIG(*) FROM finance.CustomerInvoices)
                OR (SELECT COUNT_BIG(*) FROM invoicing.CustomerInvoiceLines) <>
                (SELECT COUNT_BIG(*) FROM finance.CustomerInvoiceLines)
                THROW 51001, 'Invoice migration reconciliation failed.', 1;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // A downgrade after issuance cutover would require reconciliation of new
        // documents and counters. Never silently delete issued documents.
        throw new NotSupportedException("Commercial invoice cutover requires a reconciled database restore to roll back.");
    }
}
