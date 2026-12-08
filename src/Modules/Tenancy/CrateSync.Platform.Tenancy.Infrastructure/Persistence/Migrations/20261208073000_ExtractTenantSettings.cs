using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence.Migrations;

public partial class ExtractTenantSettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TenantSettings",
            schema: "tenancy",
            columns: table => new
            {
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LegalName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                RegistrationNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                TaxNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                BillingAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                LogoUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                BrandColour = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                BaseCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                CountryCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                Locale = table.Column<string>(type: "nvarchar(35)", maxLength: 35, nullable: true),
                TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                DateFormat = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TenantSettings", x => x.TenantId);
                table.ForeignKey(
                    name: "FK_TenantSettings_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalSchema: "tenancy",
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.Sql("""
            INSERT INTO tenancy.TenantSettings (TenantId, LegalName, RegistrationNumber, TaxNumber, BillingAddress, Email, Phone, LogoUrl, BrandColour)
            SELECT Id, LegalName, RegistrationNumber, TaxNumber, BillingAddress, Email, Phone, LogoUrl, BrandColour
            FROM tenancy.Tenants;
            """);

        migrationBuilder.DropColumn(name: "LegalName", schema: "tenancy", table: "Tenants");
        migrationBuilder.DropColumn(name: "RegistrationNumber", schema: "tenancy", table: "Tenants");
        migrationBuilder.DropColumn(name: "TaxNumber", schema: "tenancy", table: "Tenants");
        migrationBuilder.DropColumn(name: "BillingAddress", schema: "tenancy", table: "Tenants");
        migrationBuilder.DropColumn(name: "Email", schema: "tenancy", table: "Tenants");
        migrationBuilder.DropColumn(name: "Phone", schema: "tenancy", table: "Tenants");
        migrationBuilder.DropColumn(name: "LogoUrl", schema: "tenancy", table: "Tenants");
        migrationBuilder.DropColumn(name: "BrandColour", schema: "tenancy", table: "Tenants");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "LegalName", schema: "tenancy", table: "Tenants",
            type: "nvarchar(200)", maxLength: 200, nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RegistrationNumber", schema: "tenancy", table: "Tenants",
            type: "nvarchar(100)", maxLength: 100, nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TaxNumber", schema: "tenancy", table: "Tenants",
            type: "nvarchar(100)", maxLength: 100, nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BillingAddress", schema: "tenancy", table: "Tenants",
            type: "nvarchar(500)", maxLength: 500, nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Email", schema: "tenancy", table: "Tenants",
            type: "nvarchar(254)", maxLength: 254, nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Phone", schema: "tenancy", table: "Tenants",
            type: "nvarchar(50)", maxLength: 50, nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "LogoUrl", schema: "tenancy", table: "Tenants",
            type: "nvarchar(1000)", maxLength: 1000, nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BrandColour", schema: "tenancy", table: "Tenants",
            type: "nvarchar(7)", maxLength: 7, nullable: true);

        migrationBuilder.Sql("""
            UPDATE t SET
                t.LegalName = s.LegalName,
                t.RegistrationNumber = s.RegistrationNumber,
                t.TaxNumber = s.TaxNumber,
                t.BillingAddress = s.BillingAddress,
                t.Email = s.Email,
                t.Phone = s.Phone,
                t.LogoUrl = s.LogoUrl,
                t.BrandColour = s.BrandColour
            FROM tenancy.Tenants t
            INNER JOIN tenancy.TenantSettings s ON s.TenantId = t.Id;
            """);

        migrationBuilder.DropTable(name: "TenantSettings", schema: "tenancy");
    }
}
