using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace CrateSync.Platform.Finance.Infrastructure.Persistence.Migrations;

// SQL-owned audit table, written inside the Sales confirmation transaction.
public partial class AddCreditOverrideAudit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE finance.CreditOverrideAudit (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                TenantId uniqueidentifier NOT NULL,
                CustomerId uniqueidentifier NOT NULL,
                SalesOrderId uniqueidentifier NOT NULL,
                Currency nvarchar(3) NOT NULL,
                CreditLimit decimal(28,2) NOT NULL,
                ExposureBefore decimal(28,2) NOT NULL,
                OrderAmount decimal(28,2) NOT NULL,
                ApprovedBy uniqueidentifier NOT NULL,
                Reason nvarchar(500) NOT NULL,
                ApprovedAtUtc datetimeoffset NOT NULL
            );
            CREATE UNIQUE INDEX IX_CreditOverrideAudit_Tenant_Order ON finance.CreditOverrideAudit(TenantId,SalesOrderId);
            CREATE INDEX IX_CreditOverrideAudit_Tenant_Date ON finance.CreditOverrideAudit(TenantId,ApprovedAtUtc);
            """);
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE finance.CreditOverrideAudit;");
}
