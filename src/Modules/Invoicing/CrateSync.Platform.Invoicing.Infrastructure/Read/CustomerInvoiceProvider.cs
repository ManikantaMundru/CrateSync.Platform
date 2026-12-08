using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Invoicing.Contracts;
using Dapper;

namespace CrateSync.Platform.Invoicing.Infrastructure.Read;

internal sealed class CustomerInvoiceProvider(ISqlConnectionFactory connectionFactory) : ICustomerInvoiceProvider
{
    public async Task<CustomerInvoiceSummary?> GetBySalesOrderIdAsync(
        Guid tenantId, Guid salesOrderId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT i.Id AS InvoiceId, i.TenantId, i.CustomerId, i.SalesOrderId,
                i.InvoiceNumber, i.Currency,
                CASE i.Status WHEN 1 THEN 'Issued' WHEN 2 THEN 'Void' ELSE 'Unknown' END AS Status,
                CAST(COALESCE(lines.Total, 0) AS decimal(28, 2)) AS TotalAmount,
                i.IssuedAtUtc, i.DueAtUtc
            FROM invoicing.CustomerInvoices i
            OUTER APPLY (
                SELECT SUM(Quantity * UnitPrice) AS Total
                FROM invoicing.CustomerInvoiceLines
                WHERE CustomerInvoiceId = i.Id
            ) lines
            WHERE i.TenantId = @TenantId AND i.SalesOrderId = @SalesOrderId;
            """;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<CustomerInvoiceSummary>(
            new CommandDefinition(sql, new { TenantId = tenantId, SalesOrderId = salesOrderId },
                cancellationToken: cancellationToken));
    }
}
