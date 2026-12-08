using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence.Migrations;

public partial class AddTenantCompanySettings : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "LegalName",
            schema: "tenancy",
            table: "Tenants",
            type: "nvarchar(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RegistrationNumber",
            schema: "tenancy",
            table: "Tenants",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TaxNumber",
            schema: "tenancy",
            table: "Tenants",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BillingAddress",
            schema: "tenancy",
            table: "Tenants",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Email",
            schema: "tenancy",
            table: "Tenants",
            type: "nvarchar(254)",
            maxLength: 254,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Phone",
            schema: "tenancy",
            table: "Tenants",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "LogoUrl",
            schema: "tenancy",
            table: "Tenants",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BrandColour",
            schema: "tenancy",
            table: "Tenants",
            type: "nvarchar(7)",
            maxLength: 7,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "LegalName",
            schema: "tenancy",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "RegistrationNumber",
            schema: "tenancy",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "TaxNumber",
            schema: "tenancy",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "BillingAddress",
            schema: "tenancy",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "Email",
            schema: "tenancy",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "Phone",
            schema: "tenancy",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "LogoUrl",
            schema: "tenancy",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "BrandColour",
            schema: "tenancy",
            table: "Tenants");
    }
}
