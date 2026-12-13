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
            _ => throw new ArgumentException("Unknown report.", nameof(report))
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var records = await connection.QueryAsync(new CommandDefinition(sql,
            new { filter.TenantId, filter.WarehouseId, filter.FromUtc, filter.ToUtc,
                filter.AsOfUtc, Limit = MaximumRows + 1 },
            commandTimeout: 60, cancellationToken: cancellationToken));

        var rows = records.Select(record =>
        {
            var values = (IDictionary<string, object>)record;
            return report.Columns.Select(column => values[column.Key]).ToArray();
        }).ToArray();

        if (rows.Length > MaximumRows)
            throw new ReportLimitException();

        return new ReportResult(report, filter.AsOfUtc, rows);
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
    public ReportLimitException() : base("Report exceeds 10,000 rows. Narrow the filters or request a smaller reporting period.") { }
}
