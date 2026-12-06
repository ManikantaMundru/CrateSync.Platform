using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Migrations;

public partial class AddCustomerPaymentAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("Method", "CustomerPayments", "nvarchar(20)", maxLength:20, schema:"finance", nullable:true);
        migrationBuilder.AddColumn<string>("Notes", "CustomerPayments", "nvarchar(500)", maxLength:500, schema:"finance", nullable:true);
        migrationBuilder.AddColumn<Guid>("RecordedBy", "CustomerPayments", "uniqueidentifier", schema:"finance", nullable:true);
        migrationBuilder.AddColumn<DateTimeOffset>("RecordedAtUtc", "CustomerPayments", "datetimeoffset", schema:"finance", nullable:true);
        migrationBuilder.AddColumn<byte[]>("RowVersion", "CustomerInvoices", "rowversion", rowVersion:true, schema:"finance", nullable:false);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("Method","CustomerPayments","finance");
        migrationBuilder.DropColumn("Notes","CustomerPayments","finance");
        migrationBuilder.DropColumn("RecordedBy","CustomerPayments","finance");
        migrationBuilder.DropColumn("RecordedAtUtc","CustomerPayments","finance");
        migrationBuilder.DropColumn("RowVersion","CustomerInvoices","finance");
    }
}
