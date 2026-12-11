using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Dashboard.Application.Abstractions;
using CrateSync.Platform.Dashboard.Contracts;
using Dapper;

namespace CrateSync.Platform.Dashboard.Infrastructure.Read;

internal sealed class FinanceDashboardDetailsReader(ISqlConnectionFactory factory) : IFinanceDashboardDetailsReader
{
    public async Task<FinanceDashboardDetails> GetAsync(Guid tenantId, Guid? warehouseId, DateTimeOffset asOfUtc,
        Guid[] supplierIds, Guid[] shipmentIds, CancellationToken cancellationToken)
    {
        const string receivablesSql = """
            SET NOCOUNT ON;
            SELECT i.Id, i.InvoiceNumber, i.CustomerId, i.Currency, i.DueAtUtc, i.InvoiceDateUtc,
                COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)) AS PartnerName,
                CAST(COALESCE(l.Total, 0) - COALESCE(n.Total, 0) - COALESCE(p.Total, 0) + COALESCE(r.Total, 0)
                    AS decimal(28,2)) AS Balance
            INTO #DashboardReceivables
            FROM finance.CustomerInvoices i
            JOIN sales.SalesOrders o ON o.Id = i.SalesOrderId AND o.TenantId = i.TenantId
            LEFT JOIN partners.Customers c ON c.Id = i.CustomerId AND c.TenantId = i.TenantId
            OUTER APPLY (SELECT SUM(Quantity * UnitPrice) AS Total FROM finance.CustomerInvoiceLines
                WHERE CustomerInvoiceId = i.Id) l
            OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerCreditNotes
                WHERE CustomerInvoiceId = i.Id) n
            OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerPayments
                WHERE CustomerInvoiceId = i.Id) p
            OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerRefunds
                WHERE CustomerInvoiceId = i.Id) r
            WHERE i.TenantId = @TenantId AND i.Status IN (1, 2, 3)
                AND (@WarehouseId IS NULL OR o.WarehouseId = @WarehouseId);

            WITH Buckets AS (
                SELECT Currency, Balance,
                    CASE WHEN DueAtUtc IS NULL THEN 6
                        WHEN DueAtUtc >= @AsOfUtc THEN 1
                        WHEN DueAtUtc >= DATEADD(day, -30, @AsOfUtc) THEN 2
                        WHEN DueAtUtc >= DATEADD(day, -60, @AsOfUtc) THEN 3
                        WHEN DueAtUtc >= DATEADD(day, -90, @AsOfUtc) THEN 4
                        ELSE 5 END AS AgeBucket
                FROM #DashboardReceivables WHERE Balance > 0
            )
            SELECT Currency, CASE AgeBucket WHEN 1 THEN 'Not yet due' WHEN 2 THEN '1–30 days overdue'
                WHEN 3 THEN '31–60 days overdue' WHEN 4 THEN '61–90 days overdue'
                WHEN 5 THEN 'Over 90 days overdue' ELSE 'No due date' END AS Bucket,
                CAST(SUM(Balance) AS decimal(28,2)) AS Amount, COUNT_BIG(*) AS InvoiceCount
            FROM Buckets GROUP BY Currency, AgeBucket ORDER BY Currency, AgeBucket;

            SELECT CustomerId AS Id, PartnerName AS Name, Currency,
                CAST(SUM(CASE WHEN Balance > 0 THEN Balance ELSE 0 END) AS decimal(28,2)) AS Outstanding,
                CAST(SUM(CASE WHEN Balance > 0 AND DueAtUtc < @AsOfUtc THEN Balance ELSE 0 END) AS decimal(28,2)) AS Overdue,
                CAST(SUM(CASE WHEN Balance < 0 THEN -Balance ELSE 0 END) AS decimal(28,2)) AS RefundLiability
            FROM #DashboardReceivables WHERE Balance <> 0
            GROUP BY CustomerId, PartnerName, Currency ORDER BY Currency, Outstanding DESC, CustomerId;

            WITH Ranked AS (
                SELECT *, ROW_NUMBER() OVER (PARTITION BY Currency ORDER BY
                    CASE WHEN DueAtUtc < @AsOfUtc THEN 0 ELSE 1 END,
                    CASE WHEN DueAtUtc IS NULL THEN 1 ELSE 0 END, DueAtUtc, Balance DESC, Id) AS Rank
                FROM #DashboardReceivables WHERE Balance > 0
            )
            SELECT Id, InvoiceNumber, PartnerName, Currency, Balance AS Outstanding, DueAtUtc, InvoiceDateUtc
            FROM Ranked WHERE Rank <= 25 ORDER BY Currency, Rank;

            SELECT Id, COALESCE(NULLIF(ContainerNumber, ''), TrackingNumber) AS Name
            FROM logistics.InboundShipments WHERE TenantId = @TenantId AND Id IN @ShipmentIds;

            DROP TABLE #DashboardReceivables;
            """;
        await using var connection = await factory.OpenConnectionAsync(cancellationToken);
        FinanceAgeingRow[] ageing;
        FinancePartnerBalance[] customers;
        FinanceInvoiceAttention[] customerInvoices;
        FinanceName[] shipments;
        using (var result = await connection.QueryMultipleAsync(new CommandDefinition(receivablesSql,
            new { TenantId = tenantId, WarehouseId = warehouseId, AsOfUtc = asOfUtc, ShipmentIds = shipmentIds },
            cancellationToken: cancellationToken)))
        {
            ageing = (await result.ReadAsync<FinanceAgeingRow>()).ToArray();
            customers = (await result.ReadAsync<FinancePartnerBalance>()).ToArray();
            customerInvoices = (await result.ReadAsync<FinanceInvoiceAttention>()).ToArray();
            shipments = (await result.ReadAsync<FinanceName>()).ToArray();
        }

        if (warehouseId.HasValue)
            return new(ageing, customers, customerInvoices, [], shipments, [], []);

        // The supplier domain has no due date. The host supplies existing read-model
        // balances for invoice-age analytics; do not invent supplier payment terms.
        const string suppliersSql = """
            SELECT Id, Name FROM partners.Suppliers
            WHERE TenantId = @TenantId AND Id IN @SupplierIds;
            """;
        var suppliers = (await connection.QueryAsync<FinanceName>(new CommandDefinition(suppliersSql,
            new { TenantId = tenantId, SupplierIds = supplierIds }, cancellationToken: cancellationToken))).ToArray();
        return new(ageing, customers, customerInvoices, suppliers, shipments, [], []);
    }
}
