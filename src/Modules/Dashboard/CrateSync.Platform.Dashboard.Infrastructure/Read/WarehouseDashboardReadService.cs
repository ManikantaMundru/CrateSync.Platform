using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Dashboard.Application.Warehouses.GetWarehouseOperations;
using CrateSync.Platform.Dashboard.Contracts;
using Dapper;

namespace CrateSync.Platform.Dashboard.Infrastructure.Read;

internal sealed class WarehouseDashboardReadService(ISqlConnectionFactory factory) : IWarehouseDashboardReadService
{
    public async Task<DashboardWarehouseOperations> GetAsync(GetWarehouseOperationsQuery query, CancellationToken cancellationToken)
    {
        var scope = query.Scope;
        // This projection is intentionally never tenant-wide. The host passes only
        // warehouses the caller is authorized to administer.
        if (scope.TenantWide || scope.IsEmpty)
            return new(query.AsOfUtc, [], [], [], [], [], []);

        const string sql = """
            SET NOCOUNT ON;

            SELECT i.Id, i.SalesOrderId, i.CustomerId, i.InvoiceNumber, i.Currency, i.DueAtUtc
            INTO #WarehouseInvoices
            FROM finance.CustomerInvoices i
            JOIN sales.SalesOrders o ON o.Id = i.SalesOrderId AND o.TenantId = i.TenantId
            WHERE i.TenantId = @TenantId AND o.WarehouseId IN @WarehouseIds
                AND i.Status IN (1, 2, 3);

            SELECT i.Currency, COALESCE(NULLIF(p.Method, ''), 'Not recorded') AS Method,
                CAST(SUM(p.Amount) AS decimal(28,2)) AS Amount, COUNT_BIG(*) AS Count
            FROM #WarehouseInvoices i
            JOIN finance.CustomerPayments p ON p.CustomerInvoiceId = i.Id
            WHERE p.PaidAtUtc >= @FromUtc AND p.PaidAtUtc < @ToUtc AND p.Currency = i.Currency
            GROUP BY i.Currency, COALESCE(NULLIF(p.Method, ''), 'Not recorded')
            ORDER BY i.Currency, Amount DESC;

            SELECT b.Id, b.WarehouseId, b.ProductVarietyId, b.OriginCountry, b.BatchCode,
                CAST(b.OnHand AS bigint) - b.Reserved AS Available, b.OriginalReceivedAtUtc,
                CASE WHEN b.OriginalReceivedAtUtc IS NULL OR b.OriginalReceivedAtUtc > @AsOfUtc THEN 5
                    WHEN b.OriginalReceivedAtUtc >= DATEADD(day, -7, @AsOfUtc) THEN 1
                    WHEN b.OriginalReceivedAtUtc >= DATEADD(day, -14, @AsOfUtc) THEN 2
                    WHEN b.OriginalReceivedAtUtc >= DATEADD(day, -30, @AsOfUtc) THEN 3
                    ELSE 4 END AS AgeBucket
            INTO #WarehouseStock
            FROM inventory.InventoryBalances b
            WHERE b.TenantId = @TenantId AND b.WarehouseId IN @WarehouseIds AND b.OnHand > b.Reserved;

            SELECT CASE AgeBucket WHEN 1 THEN '0–7 days' WHEN 2 THEN '8–14 days'
                WHEN 3 THEN '15–30 days' WHEN 4 THEN 'Over 30 days' ELSE 'Unknown age' END AS Bucket,
                SUM(Available) AS Packages
            FROM #WarehouseStock GROUP BY AgeBucket ORDER BY AgeBucket;

            SELECT TOP (20) b.Id, b.WarehouseId, w.Name AS WarehouseName,
                p.Name AS ProductName, v.Name AS VarietyName, b.OriginCountry, b.BatchCode,
                b.Available, b.OriginalReceivedAtUtc
            FROM #WarehouseStock b
            JOIN warehousing.Warehouses w ON w.Id = b.WarehouseId AND w.TenantId = @TenantId
            JOIN catalog.ProductVarieties v ON v.Id = b.ProductVarietyId
            JOIN catalog.Products p ON p.Id = v.ProductId AND p.TenantId = @TenantId
            WHERE b.AgeBucket IN (4, 5)
            ORDER BY CASE WHEN b.AgeBucket = 5 THEN 1 ELSE 0 END, b.OriginalReceivedAtUtc, b.Id;

            WITH Balances AS (
                SELECT i.Id AS InvoiceId, i.SalesOrderId, i.InvoiceNumber,
                    COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)) AS CustomerName,
                    i.Currency, i.DueAtUtc,
                    CAST(COALESCE(l.Total, 0) - COALESCE(n.Total, 0)
                        - COALESCE(p.Total, 0) + COALESCE(r.Total, 0) AS decimal(28,2)) AS Outstanding
                FROM #WarehouseInvoices i
                LEFT JOIN partners.Customers c ON c.Id = i.CustomerId AND c.TenantId = @TenantId
                OUTER APPLY (SELECT SUM(Quantity * UnitPrice) AS Total FROM finance.CustomerInvoiceLines
                    WHERE CustomerInvoiceId = i.Id) l
                OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerCreditNotes
                    WHERE CustomerInvoiceId = i.Id) n
                OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerPayments
                    WHERE CustomerInvoiceId = i.Id) p
                OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerRefunds
                    WHERE CustomerInvoiceId = i.Id) r
            ), Ranked AS (
                SELECT *, ROW_NUMBER() OVER (PARTITION BY Currency
                    ORDER BY CASE WHEN DueAtUtc < @AsOfUtc THEN 0 ELSE 1 END,
                        CASE WHEN DueAtUtc IS NULL THEN 1 ELSE 0 END, DueAtUtc, Outstanding DESC, InvoiceId) AS Rank
                FROM Balances WHERE Outstanding > 0
            )
            SELECT InvoiceId, SalesOrderId, InvoiceNumber, CustomerName, Currency, Outstanding, DueAtUtc
            FROM Ranked WHERE Rank <= 20 ORDER BY Currency, Rank;

            SELECT d.Status, COUNT_BIG(*) AS Count
            FROM logistics.ShipmentDeliveries d
            JOIN logistics.InboundShipments s ON s.Id = d.ShipmentId AND s.TenantId = @TenantId
            WHERE d.WarehouseId IN @WarehouseIds AND s.Status <> 7
            GROUP BY d.Status ORDER BY d.Status;

            SELECT TOP (20) d.Id, d.ShipmentId, w.Name AS WarehouseName,
                s.TrackingNumber, s.ContainerNumber, d.Status,
                COALESCE(a.Packages, CAST(0 AS bigint)) AS AllocatedPackages
            FROM logistics.ShipmentDeliveries d
            JOIN logistics.InboundShipments s ON s.Id = d.ShipmentId AND s.TenantId = @TenantId
            JOIN warehousing.Warehouses w ON w.Id = d.WarehouseId AND w.TenantId = @TenantId
            OUTER APPLY (SELECT SUM(CAST(Quantity AS bigint)) AS Packages
                FROM logistics.ShipmentDeliveryAllocations WHERE DeliveryId = d.Id) a
            WHERE d.WarehouseId IN @WarehouseIds AND d.Status IN (1, 2, 5) AND s.Status <> 7
            ORDER BY CASE d.Status WHEN 5 THEN 0 WHEN 2 THEN 1 ELSE 2 END, d.CreatedAtUtc, d.Id;

            DROP TABLE #WarehouseStock, #WarehouseInvoices;
            """;
        await using var connection = await factory.OpenConnectionAsync(cancellationToken);
        using var result = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new { scope.TenantId, scope.WarehouseIds, query.FromUtc, query.ToUtc, query.AsOfUtc },
            cancellationToken: cancellationToken));
        return new(query.AsOfUtc,
            (await result.ReadAsync<WarehousePaymentMethod>()).ToArray(),
            (await result.ReadAsync<WarehouseStockAge>()).ToArray(),
            (await result.ReadAsync<WarehouseAgeingBatch>()).ToArray(),
            (await result.ReadAsync<WarehouseOutstandingInvoice>()).ToArray(),
            (await result.ReadAsync<WarehouseDeliveryCount>()).ToArray(),
            (await result.ReadAsync<WarehouseDelivery>()).ToArray());
    }
}
