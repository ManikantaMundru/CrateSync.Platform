using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Reports.Application.RunReport;
using Dapper;

namespace CrateSync.Platform.Reports.Infrastructure.Read;

public sealed class ReportReader(ISqlConnectionFactory connectionFactory) : IReportReader
{
    public const int MaximumRows = 10000;

    public async Task<ReportResult> RunAsync(
        ReportDefinition report, ReportFilter filter, CancellationToken cancellationToken)
    {
        var sql = report.Id switch
        {
            "stock-on-hand" => Stock,
            "stock-ageing" => Ageing,
            "sales-register" => Sales,
            "receivables" => Receivables,
            "receivables-ageing" => ReceivablesAgeing,
            "customer-collections" => Collections,
            "daily-sales" => DailySales,
            "customer-sales" => CustomerSales,
            "shipment-tracking" => Shipments,
            "receipt-discrepancies" => Discrepancies,
            "stock-movements" => Movements,
            "warehouse-transfers" => Transfers,
            _ => throw new ArgumentException("Unknown report.", nameof(report))
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var records = await connection.QueryAsync(new CommandDefinition(sql,
            new { filter.TenantId, filter.WarehouseId, filter.FromUtc, filter.ToUtc,
                filter.AsOfUtc, Limit = MaximumRows + 1 },
            commandTimeout: 60, cancellationToken: cancellationToken));

        var rows = records.Cast<IDictionary<string, object>>().Select(values =>
        {
            return report.Columns.Select(column => values[column.Key]).ToArray();
        }).ToArray();

        if (rows.Length > MaximumRows)
            throw new ReportLimitException();

        if (!string.IsNullOrWhiteSpace(filter.Search))
            rows = rows.Where(row => row.Any(value => value is string text &&
                text.Contains(filter.Search, StringComparison.OrdinalIgnoreCase))).ToArray();

        return new ReportResult(report, filter.AsOfUtc, rows, ReportTotals.Calculate(report, rows));
    }

    private const string Stock = """
        SELECT TOP (@Limit) w.Name AS Warehouse, p.Name AS Product, v.Name AS Variety,
            b.OriginCountry AS Origin, b.BatchCode AS Batch, b.PackWeightKg AS PackWeight,
            b.OnHand, b.Reserved, b.OnHand - b.Reserved AS Available
        FROM inventory.InventoryBalances b
        JOIN warehousing.Warehouses w ON w.Id = b.WarehouseId AND w.TenantId = b.TenantId
        JOIN catalog.ProductVarieties v ON v.Id = b.ProductVarietyId
        JOIN catalog.Products p ON p.Id = v.ProductId AND p.TenantId = b.TenantId
        WHERE b.TenantId = @TenantId AND (@WarehouseId IS NULL OR b.WarehouseId = @WarehouseId)
            AND (b.OnHand <> 0 OR b.Reserved <> 0)
        ORDER BY w.Name, p.Name, v.Name, b.Id;
        """;

    private const string Ageing = """
        SELECT TOP (@Limit) w.Name AS Warehouse, p.Name AS Product, v.Name AS Variety,
            b.OriginCountry AS Origin, b.BatchCode AS Batch, b.OriginalReceivedAtUtc AS ReceivedUtc,
            a.AgeDays,
            CASE WHEN a.AgeDays IS NULL OR a.AgeDays < 0 THEN 'Unknown'
                 WHEN a.AgeDays <= 15 THEN '0-15 days'
                 WHEN a.AgeDays <= 30 THEN '16-30 days'
                 WHEN a.AgeDays <= 60 THEN '31-60 days'
                 ELSE 'Over 60 days' END AS AgeBucket,
            b.OnHand - b.Reserved AS Available
        FROM inventory.InventoryBalances b
        JOIN warehousing.Warehouses w ON w.Id = b.WarehouseId AND w.TenantId = b.TenantId
        JOIN catalog.ProductVarieties v ON v.Id = b.ProductVarietyId
        JOIN catalog.Products p ON p.Id = v.ProductId AND p.TenantId = b.TenantId
        CROSS APPLY (SELECT DATEDIFF(day, b.OriginalReceivedAtUtc, @AsOfUtc) AS AgeDays) a
        WHERE b.TenantId = @TenantId AND (@WarehouseId IS NULL OR b.WarehouseId = @WarehouseId)
            AND b.OnHand > b.Reserved
        ORDER BY a.AgeDays DESC, b.Id;
        """;

    private const string Sales = """
        SELECT TOP (@Limit) o.FulfilledAtUtc AS FulfilledUtc, o.OrderNumber,
            COALESCE(c.Name, CONVERT(nvarchar(36), o.CustomerId)) AS Customer,
            w.Name AS Warehouse, p.Name AS Product, v.Name AS Variety,
            l.OriginCountry AS Origin, l.BatchCode AS Batch, l.Quantity, l.UnitPrice, l.Currency,
            CAST(l.Quantity * l.UnitPrice AS decimal(28,2)) AS GrossSales
        FROM sales.SalesOrders o
        JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
        JOIN warehousing.Warehouses w ON w.Id = o.WarehouseId AND w.TenantId = o.TenantId
        JOIN catalog.ProductVarieties v ON v.Id = l.ProductVarietyId
        JOIN catalog.Products p ON p.Id = v.ProductId AND p.TenantId = o.TenantId
        LEFT JOIN partners.Customers c ON c.Id = o.CustomerId AND c.TenantId = o.TenantId
        WHERE o.TenantId = @TenantId AND o.Status = 5
            AND o.FulfilledAtUtc >= @FromUtc AND o.FulfilledAtUtc < @ToUtc
            AND (@WarehouseId IS NULL OR o.WarehouseId = @WarehouseId)
        ORDER BY o.FulfilledAtUtc DESC, o.Id, l.Id;
        """;

    private const string DailySales = """
        SELECT TOP (@Limit) CAST(SWITCHOFFSET(o.FulfilledAtUtc, '+00:00') AS date) AS SalesDay,
            l.Currency, COUNT_BIG(DISTINCT o.Id) AS Orders,
            SUM(CAST(l.Quantity AS bigint)) AS Quantity,
            CAST(SUM(l.Quantity * l.UnitPrice) AS decimal(28,2)) AS GrossSales
        FROM sales.SalesOrders o
        JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
        WHERE o.TenantId = @TenantId AND o.Status = 5
            AND o.FulfilledAtUtc >= @FromUtc AND o.FulfilledAtUtc < @ToUtc
            AND (@WarehouseId IS NULL OR o.WarehouseId = @WarehouseId)
        GROUP BY CAST(SWITCHOFFSET(o.FulfilledAtUtc, '+00:00') AS date), l.Currency
        ORDER BY SalesDay DESC, l.Currency;
        """;

    private const string CustomerSales = """
        SELECT TOP (@Limit) COALESCE(c.Name, CONVERT(nvarchar(36), o.CustomerId)) AS Customer,
            l.Currency, COUNT_BIG(DISTINCT o.Id) AS Orders,
            SUM(CAST(l.Quantity AS bigint)) AS Quantity,
            CAST(SUM(l.Quantity * l.UnitPrice) AS decimal(28,2)) AS GrossSales
        FROM sales.SalesOrders o
        JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
        LEFT JOIN partners.Customers c ON c.Id = o.CustomerId AND c.TenantId = o.TenantId
        WHERE o.TenantId = @TenantId AND o.Status = 5
            AND o.FulfilledAtUtc >= @FromUtc AND o.FulfilledAtUtc < @ToUtc
            AND (@WarehouseId IS NULL OR o.WarehouseId = @WarehouseId)
        GROUP BY o.CustomerId, c.Name, l.Currency
        ORDER BY l.Currency, GrossSales DESC, o.CustomerId;
        """;

    private const string Shipments = """
        SELECT TOP (@Limit) s.TrackingNumber AS Tracking, s.ContainerNumber AS Container,
            COALESCE(p.Name, CONVERT(nvarchar(36), s.SupplierId)) AS Supplier,
            s.OriginCountry AS Origin,
            CASE s.Status WHEN 1 THEN 'Draft' WHEN 2 THEN 'Shipped' WHEN 3 THEN 'Arrived'
                WHEN 4 THEN 'Receiving' WHEN 5 THEN 'Partially received' WHEN 6 THEN 'Received'
                WHEN 7 THEN 'Cancelled' WHEN 8 THEN 'Received with discrepancies' ELSE 'Unknown' END AS Status,
            CASE s.CustomsStatus WHEN 1 THEN 'Not started' WHEN 2 THEN 'Bill of entry filed'
                WHEN 3 THEN 'Assessment' WHEN 4 THEN 'Examination' WHEN 5 THEN 'Query raised'
                WHEN 6 THEN 'Held' WHEN 7 THEN 'Cleared' WHEN 8 THEN 'Out of charge'
                WHEN 9 THEN 'Rejected' ELSE 'Unknown' END AS Customs,
            s.ExpectedArrivalAtUtc AS ExpectedArrival, s.ArrivedAtUtc AS Arrived,
            COALESCE(a.Expected, 0) AS Expected, COALESCE(a.Received, 0) AS Received
        FROM logistics.InboundShipments s
        LEFT JOIN partners.Suppliers p ON p.Id = s.SupplierId AND p.TenantId = s.TenantId
        OUTER APPLY (SELECT SUM(CAST(ExpectedQuantity AS bigint)) AS Expected,
            SUM(CAST(ReceivedQuantity AS bigint)) AS Received
            FROM logistics.InboundShipmentLines WHERE ShipmentId = s.Id) a
        WHERE s.TenantId = @TenantId AND s.CreatedAtUtc >= @FromUtc AND s.CreatedAtUtc < @ToUtc
        ORDER BY s.CreatedAtUtc DESC, s.Id;
        """;

    private const string Discrepancies = """
        SELECT TOP (@Limit) d.ReceivedAtUtc AS ReceivedUtc, s.TrackingNumber AS Tracking,
            w.Name AS Warehouse, p.Name AS Product, v.Name AS Variety, l.BatchCode AS Batch,
            a.Quantity AS Allocated, a.AcceptedQuantity AS Accepted,
            a.DamagedQuantity AS Damaged, a.MissingQuantity AS Missing
        FROM logistics.ShipmentDeliveryAllocations a
        JOIN logistics.ShipmentDeliveries d ON d.Id = a.DeliveryId
        JOIN logistics.InboundShipments s ON s.Id = d.ShipmentId
        JOIN logistics.InboundShipmentLines l ON l.Id = a.ShipmentLineId AND l.ShipmentId = s.Id
        JOIN warehousing.Warehouses w ON w.Id = d.WarehouseId AND w.TenantId = s.TenantId
        JOIN catalog.ProductVarieties v ON v.Id = l.ProductVarietyId
        JOIN catalog.Products p ON p.Id = v.ProductId AND p.TenantId = s.TenantId
        WHERE s.TenantId = @TenantId AND d.Status = 3
            AND d.ReceivedAtUtc >= @FromUtc AND d.ReceivedAtUtc < @ToUtc
            AND (@WarehouseId IS NULL OR d.WarehouseId = @WarehouseId)
            AND (a.DamagedQuantity > 0 OR a.MissingQuantity > 0)
        ORDER BY d.ReceivedAtUtc DESC, a.Id;
        """;

    private const string Movements = """
        SELECT TOP (@Limit) m.OccurredAtUtc AS OccurredUtc, w.Name AS Warehouse,
            p.Name AS Product, v.Name AS Variety, b.OriginCountry AS Origin, b.BatchCode AS Batch,
            CASE m.Type WHEN 1 THEN 'Received' WHEN 2 THEN 'Reserved' WHEN 3 THEN 'Reservation released'
                WHEN 4 THEN 'Dispatched' WHEN 5 THEN 'Adjusted' WHEN 6 THEN 'Transfer out'
                WHEN 7 THEN 'Transfer in' ELSE 'Other' END AS Movement,
            m.OnHandChange, m.ReservedChange, m.OnHandAfter, m.ReservedAfter
        FROM inventory.StockMovements m
        JOIN inventory.InventoryBalances b ON b.Id = m.InventoryBalanceId
        JOIN warehousing.Warehouses w ON w.Id = b.WarehouseId AND w.TenantId = b.TenantId
        JOIN catalog.ProductVarieties v ON v.Id = b.ProductVarietyId
        JOIN catalog.Products p ON p.Id = v.ProductId AND p.TenantId = b.TenantId
        WHERE b.TenantId = @TenantId AND m.OccurredAtUtc >= @FromUtc AND m.OccurredAtUtc < @ToUtc
            AND (@WarehouseId IS NULL OR b.WarehouseId = @WarehouseId)
        ORDER BY m.OccurredAtUtc DESC, m.Id;
        """;

    private const string Transfers = """
        SELECT TOP (@Limit) t.CreatedAtUtc AS CreatedUtc, src.Name AS Source, dst.Name AS Destination,
            p.Name AS Product, v.Name AS Variety, t.OriginCountry AS Origin, t.BatchCode AS Batch,
            t.Status, t.Quantity, t.Accepted, t.Damaged, t.Missing
        FROM inventory.WarehouseTransfers t
        JOIN warehousing.Warehouses src ON src.Id = t.SourceWarehouseId AND src.TenantId = t.TenantId
        JOIN warehousing.Warehouses dst ON dst.Id = t.DestinationWarehouseId AND dst.TenantId = t.TenantId
        JOIN catalog.ProductVarieties v ON v.Id = t.ProductVarietyId
        JOIN catalog.Products p ON p.Id = v.ProductId AND p.TenantId = t.TenantId
        WHERE t.TenantId = @TenantId AND t.CreatedAtUtc >= @FromUtc AND t.CreatedAtUtc < @ToUtc
            AND (@WarehouseId IS NULL OR t.SourceWarehouseId = @WarehouseId OR t.DestinationWarehouseId = @WarehouseId)
        ORDER BY t.CreatedAtUtc DESC, t.Id;
        """;

    private const string ReceivablesAgeing = """
        WITH Balances AS (
            SELECT i.CustomerId, COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)) AS Customer,
                i.Currency, a.Balance,
                CASE WHEN i.DueAtUtc IS NULL THEN 'No due date'
                     WHEN i.DueAtUtc >= @AsOfUtc THEN 'Not due'
                     WHEN DATEDIFF(day, i.DueAtUtc, @AsOfUtc) <= 30 THEN '1-30 days overdue'
                     WHEN DATEDIFF(day, i.DueAtUtc, @AsOfUtc) <= 60 THEN '31-60 days overdue'
                     WHEN DATEDIFF(day, i.DueAtUtc, @AsOfUtc) <= 90 THEN '61-90 days overdue'
                     ELSE 'Over 90 days overdue' END AS AgeBucket
            FROM finance.CustomerInvoices i
            LEFT JOIN partners.Customers c ON c.Id = i.CustomerId AND c.TenantId = i.TenantId
            OUTER APPLY (SELECT SUM(Quantity * UnitPrice) AS Total FROM finance.CustomerInvoiceLines WHERE CustomerInvoiceId = i.Id) l
            OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerCreditNotes WHERE CustomerInvoiceId = i.Id) n
            OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerPayments WHERE CustomerInvoiceId = i.Id) p
            OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerRefunds WHERE CustomerInvoiceId = i.Id) r
            CROSS APPLY (SELECT COALESCE(l.Total, 0) - COALESCE(n.Total, 0)
                - COALESCE(p.Total, 0) + COALESCE(r.Total, 0) AS Balance) a
            WHERE i.TenantId = @TenantId AND i.Status IN (1, 2, 3) AND a.Balance > 0
        )
        SELECT TOP (@Limit) Customer, Currency, AgeBucket, COUNT_BIG(*) AS Invoices,
            CAST(SUM(Balance) AS decimal(28,2)) AS Outstanding
        FROM Balances
        GROUP BY CustomerId, Customer, Currency, AgeBucket
        ORDER BY Currency, Customer, CustomerId, AgeBucket;
        """;

    private const string Collections = """
        WITH Transactions AS (
            SELECT p.Id, p.PaidAtUtc AS PaidUtc, i.InvoiceNumber,
                COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)) AS Customer,
                'Receipt' AS Direction, p.Currency, p.Amount AS Receipts,
                CAST(0 AS decimal(28,2)) AS Refunds, p.Amount AS NetCollections
            FROM finance.CustomerPayments p
            JOIN finance.CustomerInvoices i ON i.Id = p.CustomerInvoiceId AND i.TenantId = @TenantId
            LEFT JOIN partners.Customers c ON c.Id = i.CustomerId AND c.TenantId = i.TenantId
            WHERE i.Status IN (1,2,3) AND p.Amount > 0 AND p.Currency = i.Currency
                AND p.PaidAtUtc >= @FromUtc AND p.PaidAtUtc < @ToUtc
            UNION ALL
            SELECT r.Id, r.RefundedAtUtc, i.InvoiceNumber,
                COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)),
                'Refund', r.Currency, CAST(0 AS decimal(28,2)), r.Amount, -r.Amount
            FROM finance.CustomerRefunds r
            JOIN finance.CustomerInvoices i ON i.Id = r.CustomerInvoiceId AND i.TenantId = @TenantId
            LEFT JOIN partners.Customers c ON c.Id = i.CustomerId AND c.TenantId = i.TenantId
            WHERE i.Status IN (1,2,3) AND r.Amount > 0 AND r.Currency = i.Currency
                AND r.RefundedAtUtc >= @FromUtc AND r.RefundedAtUtc < @ToUtc
        )
        SELECT TOP (@Limit) PaidUtc, InvoiceNumber, Customer, Direction, Currency,
            Receipts, Refunds, NetCollections
        FROM Transactions ORDER BY PaidUtc DESC, Direction, Id;
        """;

    private const string Receivables = """
        SELECT TOP (@Limit) i.InvoiceNumber,
            COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)) AS Customer,
            i.InvoiceDateUtc, i.DueAtUtc, i.Currency,
            CAST(COALESCE(l.Total, 0) AS decimal(28,2)) AS Invoiced,
            CAST(COALESCE(n.Total, 0) AS decimal(28,2)) AS Credits,
            CAST(COALESCE(p.Total, 0) AS decimal(28,2)) AS Payments,
            CAST(COALESCE(r.Total, 0) AS decimal(28,2)) AS Refunds,
            CAST(a.Balance AS decimal(28,2)) AS Outstanding,
            CASE WHEN i.DueAtUtc IS NULL THEN NULL
                 WHEN i.DueAtUtc >= @AsOfUtc THEN 0
                 ELSE DATEDIFF(day, i.DueAtUtc, @AsOfUtc) END AS OverdueDays
        FROM finance.CustomerInvoices i
        LEFT JOIN partners.Customers c ON c.Id = i.CustomerId AND c.TenantId = i.TenantId
        OUTER APPLY (SELECT SUM(Quantity * UnitPrice) AS Total FROM finance.CustomerInvoiceLines WHERE CustomerInvoiceId = i.Id) l
        OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerCreditNotes WHERE CustomerInvoiceId = i.Id) n
        OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerPayments WHERE CustomerInvoiceId = i.Id) p
        OUTER APPLY (SELECT SUM(Amount) AS Total FROM finance.CustomerRefunds WHERE CustomerInvoiceId = i.Id) r
        CROSS APPLY (SELECT COALESCE(l.Total, 0) - COALESCE(n.Total, 0)
            - COALESCE(p.Total, 0) + COALESCE(r.Total, 0) AS Balance) a
        WHERE i.TenantId = @TenantId AND i.Status IN (1, 2, 3) AND a.Balance > 0
        ORDER BY i.DueAtUtc, i.Id;
        """;
}

public sealed class ReportLimitException : Exception
{
    public ReportLimitException(string message = "Report exceeds 10,000 rows. Narrow the filters or request a smaller reporting period.") : base(message) { }
}
