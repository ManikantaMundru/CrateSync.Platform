using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Dashboard.Application.Operations.GetOperations;
using CrateSync.Platform.Dashboard.Contracts;
using Dapper;

namespace CrateSync.Platform.Dashboard.Infrastructure.Read;

internal sealed class DashboardOperationsReadService(ISqlConnectionFactory factory) : IDashboardOperationsReadService
{
    public async Task<DashboardOperations> GetAsync(GetDashboardOperationsQuery query, CancellationToken cancellationToken)
    {
        var scope = query.Scope;
        if (scope.IsEmpty)
            return new(query.AsOfUtc, [], [], [], [], [], [], 0, 0, false);

        // Convert each transaction timestamp to a tenant-local day in SQL using explicit
        // UTC intervals. This avoids assuming that SQL Server and .NET share zone IDs.
        var intervals = new List<DayInterval>();
        for (var day = query.From; day <= query.To; day = day.AddDays(1))
        {
            intervals.Add(new(day, Boundary(day, query.Zone), Boundary(day.AddDays(1), query.Zone)));
        }
        var fromUtc = intervals[0].Start;
        var toUtc = intervals[^1].End;
        var daysJson = System.Text.Json.JsonSerializer.Serialize(intervals.Select(interval => new
        {
            Day = interval.Day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            FromUtc = interval.Start,
            ToUtc = interval.End
        }));

        const string sql = """
            SET NOCOUNT ON;
            SELECT o.Id, o.WarehouseId, o.CustomerId, o.FulfilledAtUtc
            INTO #DashboardOrders
            FROM sales.SalesOrders o
            WHERE o.TenantId = @TenantId AND o.Status = 5
                AND (@TenantWide = 1 OR o.WarehouseId IN @WarehouseIds);

            SELECT o.Id AS OrderId, o.WarehouseId, o.CustomerId, o.FulfilledAtUtc,
                l.ProductVarietyId, l.Currency, CAST(l.Quantity AS bigint) AS Packages,
                CAST(l.Quantity * l.UnitPrice AS decimal(28,2)) AS GrossSales
            INTO #DashboardSales
            FROM #DashboardOrders o
            JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
            WHERE o.FulfilledAtUtc >= @FromUtc AND o.FulfilledAtUtc < @ToUtc;

            SELECT i.Id, i.Currency, o.WarehouseId, o.CustomerId
            INTO #DashboardInvoices
            FROM finance.CustomerInvoices i
            JOIN #DashboardOrders o ON o.Id = i.SalesOrderId
            WHERE i.TenantId = @TenantId AND i.Status IN (1, 2, 3);

            SELECT i.WarehouseId, i.CustomerId, i.Currency, p.PaidAtUtc AS OccurredAtUtc,
                CAST(p.Amount AS decimal(28,2)) AS Amount
            INTO #DashboardCash
            FROM #DashboardInvoices i JOIN finance.CustomerPayments p ON p.CustomerInvoiceId = i.Id
            WHERE p.PaidAtUtc >= @FromUtc AND p.PaidAtUtc < @ToUtc AND p.Currency = i.Currency
            UNION ALL
            SELECT i.WarehouseId, i.CustomerId, i.Currency, r.RefundedAtUtc,
                CAST(-r.Amount AS decimal(28,2))
            FROM #DashboardInvoices i JOIN finance.CustomerRefunds r ON r.CustomerInvoiceId = i.Id
            WHERE r.RefundedAtUtc >= @FromUtc AND r.RefundedAtUtc < @ToUtc AND r.Currency = i.Currency;

            WITH Days AS (
                SELECT Day, FromUtc, ToUtc FROM OPENJSON(@DaysJson)
                WITH (Day date '$.Day', FromUtc datetimeoffset '$.FromUtc', ToUtc datetimeoffset '$.ToUtc')
            ), Movements AS (
                SELECT FulfilledAtUtc AS OccurredAtUtc, Currency, GrossSales,
                    CAST(0 AS decimal(28,2)) AS NetCollections FROM #DashboardSales
                UNION ALL
                SELECT OccurredAtUtc, Currency, 0, Amount FROM #DashboardCash
            )
            SELECT d.Day, m.Currency, CAST(SUM(m.GrossSales) AS decimal(28,2)) AS GrossSales,
                CAST(SUM(m.NetCollections) AS decimal(28,2)) AS NetCollections
            FROM Days d JOIN Movements m ON m.OccurredAtUtc >= d.FromUtc AND m.OccurredAtUtc < d.ToUtc
            GROUP BY d.Day, m.Currency ORDER BY d.Day, m.Currency;

            WITH Metrics AS (
                SELECT WarehouseId AS Id, Currency, SUM(GrossSales) AS GrossSales,
                    CAST(0 AS decimal(28,2)) AS NetCollections, SUM(Packages) AS Packages,
                    COUNT_BIG(DISTINCT OrderId) AS Orders
                FROM #DashboardSales GROUP BY WarehouseId, Currency
                UNION ALL
                SELECT WarehouseId, Currency, 0, SUM(Amount), 0, 0
                FROM #DashboardCash GROUP BY WarehouseId, Currency
            )
            SELECT m.Id, COALESCE(w.Name, CONVERT(nvarchar(36), m.Id)) AS Name, m.Currency,
                CAST(SUM(m.GrossSales) AS decimal(28,2)) AS GrossSales,
                CAST(SUM(m.NetCollections) AS decimal(28,2)) AS NetCollections,
                SUM(m.Packages) AS Packages, SUM(m.Orders) AS Orders
            FROM Metrics m LEFT JOIN warehousing.Warehouses w ON w.Id = m.Id AND w.TenantId = @TenantId
            GROUP BY m.Id, w.Name, m.Currency ORDER BY m.Currency, GrossSales DESC, m.Id;

            WITH Ranked AS (
                SELECT p.Id, p.Name, s.Currency, CAST(SUM(s.GrossSales) AS decimal(28,2)) AS GrossSales,
                    CAST(0 AS decimal(28,2)) AS NetCollections, SUM(s.Packages) AS Packages,
                    COUNT_BIG(DISTINCT s.OrderId) AS Orders,
                    ROW_NUMBER() OVER (PARTITION BY s.Currency ORDER BY SUM(s.GrossSales) DESC, p.Id) AS Rank
                FROM #DashboardSales s JOIN catalog.ProductVarieties v ON v.Id = s.ProductVarietyId
                JOIN catalog.Products p ON p.Id = v.ProductId AND p.TenantId = @TenantId
                GROUP BY p.Id, p.Name, s.Currency
            )
            SELECT Id, Name, Currency, GrossSales, NetCollections, Packages, Orders
            FROM Ranked WHERE Rank <= 10 ORDER BY Currency, Rank;

            WITH Metrics AS (
                SELECT CustomerId AS Id, Currency, SUM(GrossSales) AS GrossSales,
                    CAST(0 AS decimal(28,2)) AS NetCollections, SUM(Packages) AS Packages,
                    COUNT_BIG(DISTINCT OrderId) AS Orders
                FROM #DashboardSales GROUP BY CustomerId, Currency
                UNION ALL
                SELECT CustomerId, Currency, 0, SUM(Amount), 0, 0 FROM #DashboardCash GROUP BY CustomerId, Currency
            ), Ranked AS (
                SELECT m.Id, COALESCE(c.Name, CONVERT(nvarchar(36), m.Id)) AS Name, m.Currency,
                    CAST(SUM(m.GrossSales) AS decimal(28,2)) AS GrossSales,
                    CAST(SUM(m.NetCollections) AS decimal(28,2)) AS NetCollections,
                    SUM(m.Packages) AS Packages, SUM(m.Orders) AS Orders,
                    ROW_NUMBER() OVER (PARTITION BY m.Currency ORDER BY SUM(m.GrossSales) DESC, m.Id) AS Rank
                FROM Metrics m LEFT JOIN partners.Customers c ON c.Id = m.Id AND c.TenantId = @TenantId
                GROUP BY m.Id, c.Name, m.Currency HAVING SUM(m.GrossSales) > 0
            )
            SELECT Id, Name, Currency, GrossSales, NetCollections, Packages, Orders
            FROM Ranked WHERE Rank <= 10 ORDER BY Currency, Rank;

            DROP TABLE #DashboardCash, #DashboardInvoices, #DashboardSales, #DashboardOrders;
            """;
        await using var connection = await factory.OpenConnectionAsync(cancellationToken);
        DashboardTrendPoint[] trend;
        DashboardPerformanceRow[] warehouses, products, customers;
        using (var result = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new { scope.TenantId, scope.TenantWide, scope.WarehouseIds, FromUtc = fromUtc, ToUtc = toUtc, DaysJson = daysJson },
            cancellationToken: cancellationToken)))
        {
            var rows = await result.ReadAsync<TrendRow>();
            trend = rows.Select(row => new DashboardTrendPoint(DateOnly.FromDateTime(row.Day),
                row.Currency, row.GrossSales, row.NetCollections)).ToArray();
            warehouses = (await result.ReadAsync<DashboardPerformanceRow>()).ToArray();
            products = (await result.ReadAsync<DashboardPerformanceRow>()).ToArray();
            customers = (await result.ReadAsync<DashboardPerformanceRow>()).ToArray();
        }

        if (!query.IncludeTenantLogistics || !scope.TenantWide)
            return new(query.AsOfUtc, trend, warehouses, products, customers, [], [], 0, 0, false);

        const string logisticsSql = """
            SELECT Status, COUNT_BIG(*) AS Count FROM logistics.InboundShipments
            WHERE TenantId = @TenantId GROUP BY Status ORDER BY Status;

            SELECT TOP (10) Id, TrackingNumber, ContainerNumber, OriginCountry, ExpectedArrivalAtUtc,
                CAST(CASE WHEN ExpectedArrivalAtUtc < @AsOfUtc THEN 1 ELSE 0 END AS bit) AS Overdue
            FROM logistics.InboundShipments
            WHERE TenantId = @TenantId AND Status = 2
            ORDER BY ExpectedArrivalAtUtc, Id;

            SELECT COUNT_BIG(CASE WHEN Status = 2 AND ExpectedArrivalAtUtc < @AsOfUtc THEN 1 END) AS OverdueArrivals,
                COUNT_BIG(CASE WHEN Status = 8 THEN 1 END) AS ShipmentsWithDiscrepancies
            FROM logistics.InboundShipments WHERE TenantId = @TenantId;
            """;
        using var logistics = await connection.QueryMultipleAsync(new CommandDefinition(logisticsSql,
            new { scope.TenantId, query.AsOfUtc }, cancellationToken: cancellationToken));
        var shipments = (await logistics.ReadAsync<DashboardShipmentStatus>()).ToArray();
        var arrivals = (await logistics.ReadAsync<DashboardArrival>()).ToArray();
        var exceptions = await logistics.ReadSingleAsync<ShipmentExceptions>();
        return new(query.AsOfUtc, trend, warehouses, products, customers, shipments, arrivals,
            exceptions.OverdueArrivals, exceptions.ShipmentsWithDiscrepancies, true);
    }

    private static DateTimeOffset Boundary(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);
        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    private sealed record DayInterval(DateOnly Day, DateTimeOffset Start, DateTimeOffset End);
    private sealed record TrendRow(DateTime Day, string Currency, decimal GrossSales, decimal NetCollections);
    private sealed record ShipmentExceptions(long OverdueArrivals, long ShipmentsWithDiscrepancies);
}
