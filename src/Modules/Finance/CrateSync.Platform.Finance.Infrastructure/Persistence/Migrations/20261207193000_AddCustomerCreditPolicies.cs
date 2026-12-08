using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Migrations;

public partial class AddCustomerCreditPolicies : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            "DueAtUtc",
            "CustomerInvoices",
            "datetimeoffset",
            schema: "finance",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CustomerCreditPolicies",
            schema: "finance",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                CreditLimit = table.Column<decimal>(
                    type: "decimal(18,2)",
                    precision: 18,
                    scale: 2,
                    nullable: true),
                PaymentTermsDays = table.Column<int>(type: "int", nullable: false),
                UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table => table.PrimaryKey(
                "PK_CustomerCreditPolicies",
                x => new { x.TenantId, x.CustomerId, x.Currency }));
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("CustomerCreditPolicies", "finance");
        migrationBuilder.DropColumn("DueAtUtc", "CustomerInvoices", "finance");
    }
}
