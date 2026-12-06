using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Migrations;

public partial class AddSupplierPaymentAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("Method", "SupplierPayments", "nvarchar(20)", maxLength:20, schema:"finance", nullable:true);
        migrationBuilder.AddColumn<string>("Notes", "SupplierPayments", "nvarchar(500)", maxLength:500, schema:"finance", nullable:true);
        migrationBuilder.AddColumn<Guid>("RecordedBy", "SupplierPayments", "uniqueidentifier", schema:"finance", nullable:true);
        migrationBuilder.AddColumn<DateTimeOffset>("RecordedAtUtc", "SupplierPayments", "datetimeoffset", schema:"finance", nullable:true);
        migrationBuilder.AddColumn<byte[]>("RowVersion", "SupplierInvoices", "rowversion", rowVersion:true, schema:"finance", nullable:false);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("Method","SupplierPayments","finance");
        migrationBuilder.DropColumn("Notes","SupplierPayments","finance");
        migrationBuilder.DropColumn("RecordedBy","SupplierPayments","finance");
        migrationBuilder.DropColumn("RecordedAtUtc","SupplierPayments","finance");
        migrationBuilder.DropColumn("RowVersion","SupplierInvoices","finance");
    }
}
