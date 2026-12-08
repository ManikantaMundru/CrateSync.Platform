using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Migrations;

public partial class AddCustomerCreditNotes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CustomerCreditNotes",
            schema: "finance",
            columns: t => new
            {
                Id = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CustomerInvoiceId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SalesOrderLineId = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ReturnedQuantity = t.Column<int>(type: "int", nullable: false),
                RestockedQuantity = t.Column<int>(type: "int", nullable: false),
                Amount = t.Column<decimal>(
                    type: "decimal(18,2)",
                    precision: 18,
                    scale: 2,
                    nullable: false),
                Reason = t.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Reference = t.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                IssuedBy = t.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IssuedAtUtc = t.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: t =>
            {
                t.PrimaryKey("PK_CustomerCreditNotes", x => x.Id);
                t.ForeignKey(
                    "FK_CustomerCreditNotes_CustomerInvoices_CustomerInvoiceId",
                    x => x.CustomerInvoiceId,
                    "CustomerInvoices",
                    "Id",
                    principalSchema: "finance",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            "IX_CustomerCreditNotes_CustomerInvoiceId_Reference",
            "CustomerCreditNotes",
            new[] { "CustomerInvoiceId", "Reference" },
            schema: "finance",
            unique: true);

        migrationBuilder.CreateIndex(
            "IX_CustomerCreditNotes_SalesOrderLineId",
            "CustomerCreditNotes",
            "SalesOrderLineId",
            schema: "finance");
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("CustomerCreditNotes", "finance");
}
