using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Dashboard.Application.Abstractions;
using CrateSync.Platform.Dashboard.Contracts;
using Dapper;

namespace CrateSync.Platform.Dashboard.Infrastructure.Read;

internal sealed class DashboardReadService(ISqlConnectionFactory connectionFactory) : IDashboardReadService
{
    public async Task<IReadOnlyList<DashboardWarehouse>> GetWarehousesAsync(
        DashboardScope scope, CancellationToken cancellationToken)
    {
        if (scope.IsEmpty)
            return [];

        const string sql = """
            SELECT Id, Name FROM warehousing.Warehouses
            WHERE TenantId = @TenantId AND (@TenantWide = 1 OR Id IN @WarehouseIds)
            ORDER BY Name, Id;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<DashboardWarehouse>(new CommandDefinition(
            sql, new { scope.TenantId, scope.TenantWide, scope.WarehouseIds },
            cancellationToken: cancellationToken))).ToArray();
    }

    public async Task<DashboardOverview> GetOverviewAsync(DashboardScope scope, bool includeCollections,
        DateOnly from, DateOnly to, DateTimeOffset fromUtc, DateTimeOffset toUtc,
        DateTimeOffset asOfUtc, CancellationToken cancellationToken)
    {
        if (scope.IsEmpty)
            return new(asOfUtc, from, to, new(0, 0, 0, 0), new(0, 0, 0), []);

        const string operationalSql = """
            SELECT
                COUNT_BIG(CASE WHEN o.Status = 5 AND o.FulfilledAtUtc >= @FromUtc
                    AND o.FulfilledAtUtc < @ToUtc THEN 1 END) AS Fulfilled,
                COUNT_BIG(CASE WHEN o.Status IN (2, 3) THEN 1 END) AS AwaitingDispatch,
                COUNT_BIG(CASE WHEN o.Status = 4 THEN 1 END) AS Dispatched,
                COUNT_BIG(CASE WHEN o.Status = 5 AND o.FulfilledAtUtc >= @FromUtc
                    AND o.FulfilledAtUtc < @ToUtc AND i.Id IS NULL THEN 1 END) AS MissingInvoices
            FROM sales.SalesOrders o
            LEFT JOIN finance.CustomerInvoices i ON i.TenantId = o.TenantId AND i.SalesOrderId = o.Id
            WHERE o.TenantId = @TenantId AND (@TenantWide = 1 OR o.WarehouseId IN @WarehouseIds);

            SELECT COALESCE(SUM(CAST(b.OnHand AS bigint)), 0) AS OnHand,
                COALESCE(SUM(CAST(b.Reserved AS bigint)), 0) AS Reserved,
                COALESCE(SUM(CAST(b.OnHand AS bigint) - b.Reserved), 0) AS Available
            FROM inventory.InventoryBalances b
            WHERE b.TenantId = @TenantId AND (@TenantWide = 1 OR b.WarehouseId IN @WarehouseIds);
            """;

        // Gross sales use fulfilment dates, even while the invoice outbox is pending.
        // Collections/refunds use movement dates. Receivables are current snapshots.
        // Every monetary series remains grouped by currency; no exchange-rate assumptions.
        const string collectionSql = """
            WITH ScopedOrders AS (
                SELECT Id, TenantId, Status, FulfilledAtUtc
                FROM sales.SalesOrders
                WHERE TenantId = @TenantId AND (@TenantWide = 1 OR WarehouseId IN @WarehouseIds)
            ),
            ScopedInvoices AS (
                SELECT i.Id, i.Currency, i.DueAtUtc
                FROM finance.CustomerInvoices i
                JOIN ScopedOrders o ON o.Id = i.SalesOrderId AND o.TenantId = i.TenantId
                WHERE i.TenantId = @TenantId AND i.Status IN (1, 2, 3)
            ),
            InvoiceBalances AS (
                SELECT i.Currency, i.DueAtUtc,
                    COALESCE(l.Total, 0) - COALESCE(c.Total, 0)
                    - COALESCE(p.Total, 0) + COALESCE(r.Total, 0) AS Balance
                FROM ScopedInvoices i
                OUTER APPLY (SELECT SUM(Quantity * UnitPrice) AS Total
                    FROM finance.CustomerInvoiceLines WHERE CustomerInvoiceId = i.Id) l
                OUTER APPLY (SELECT SUM(Amount) AS Total
                    FROM finance.CustomerCreditNotes WHERE CustomerInvoiceId = i.Id) c
                OUTER APPLY (SELECT SUM(Amount) AS Total
                    FROM finance.CustomerPayments WHERE CustomerInvoiceId = i.Id) p
                OUTER APPLY (SELECT SUM(Amount) AS Total
                    FROM finance.CustomerRefunds WHERE CustomerInvoiceId = i.Id) r
            ),
            Metrics AS (
                SELECT l.Currency, SUM(l.Quantity * l.UnitPrice) AS GrossSales,
                    CAST(0 AS decimal(28,2)) AS GrossCollections,
                    CAST(0 AS decimal(28,2)) AS RefundsPaid,
                    CAST(0 AS decimal(28,2)) AS Outstanding,
                    CAST(0 AS decimal(28,2)) AS Overdue,
                    CAST(0 AS decimal(28,2)) AS RefundLiability
                FROM ScopedOrders o JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
                WHERE o.Status = 5 AND o.FulfilledAtUtc >= @FromUtc AND o.FulfilledAtUtc < @ToUtc
                GROUP BY l.Currency
                UNION ALL
                SELECT i.Currency, 0, SUM(p.Amount), 0, 0, 0, 0
                FROM ScopedInvoices i JOIN finance.CustomerPayments p ON p.CustomerInvoiceId = i.Id
                WHERE p.PaidAtUtc >= @FromUtc AND p.PaidAtUtc < @ToUtc
                GROUP BY i.Currency
                UNION ALL
                SELECT i.Currency, 0, 0, SUM(r.Amount), 0, 0, 0
                FROM ScopedInvoices i JOIN finance.CustomerRefunds r ON r.CustomerInvoiceId = i.Id
                WHERE r.RefundedAtUtc >= @FromUtc AND r.RefundedAtUtc < @ToUtc
                GROUP BY i.Currency
                UNION ALL
                SELECT Currency, 0, 0, 0,
                    SUM(CASE WHEN Balance > 0 THEN Balance ELSE 0 END),
                    SUM(CASE WHEN Balance > 0 AND DueAtUtc < @AsOfUtc THEN Balance ELSE 0 END),
                    SUM(CASE WHEN Balance < 0 THEN -Balance ELSE 0 END)
                FROM InvoiceBalances GROUP BY Currency
            )
            SELECT Currency, CAST(SUM(GrossSales) AS decimal(28,2)) AS GrossSales,
                CAST(SUM(GrossCollections) AS decimal(28,2)) AS GrossCollections,
                CAST(SUM(RefundsPaid) AS decimal(28,2)) AS RefundsPaid,
                CAST(SUM(Outstanding) AS decimal(28,2)) AS Outstanding,
                CAST(SUM(Overdue) AS decimal(28,2)) AS Overdue,
                CAST(SUM(RefundLiability) AS decimal(28,2)) AS RefundLiability
            FROM Metrics GROUP BY Currency ORDER BY Currency;
            """;

        var parameters = new { scope.TenantId, scope.TenantWide, scope.WarehouseIds, FromUtc = fromUtc,
            ToUtc = toUtc, AsOfUtc = asOfUtc };
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        DashboardOrderCounts orders;
        DashboardStock stock;
        using (var result = await connection.QueryMultipleAsync(new CommandDefinition(
            operationalSql, parameters, cancellationToken: cancellationToken)))
        {
            orders = await result.ReadSingleAsync<DashboardOrderCounts>();
            stock = await result.ReadSingleAsync<DashboardStock>();
        }

        var currencies = includeCollections
            ? (await connection.QueryAsync<DashboardCurrencySummary>(new CommandDefinition(
                collectionSql, parameters, cancellationToken: cancellationToken))).ToArray()
            : [];

        return new(asOfUtc, from, to, orders, stock, currencies);
    }
}
