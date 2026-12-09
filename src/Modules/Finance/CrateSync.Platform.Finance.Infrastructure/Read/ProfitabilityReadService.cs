using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Finance.Application.Profitability;
using Dapper;

namespace CrateSync.Platform.Finance.Infrastructure.Read;

internal sealed class ProfitabilityReadService(ISqlConnectionFactory connectionFactory) : IProfitabilityReadService
{
    public async Task<IReadOnlyCollection<ProfitabilitySale>> SearchAsync(
        Guid tenantId,
        SearchProfitabilityQuery query,
        CancellationToken cancellationToken
    )
    {
        const string sql = """
            SELECT
                l.Id AS LineId,
                o.Id AS OrderId,
                o.OrderNumber,
                o.FulfilledAtUtc,
                o.CustomerId,
                COALESCE(c.Name, CONVERT(nvarchar(36), o.CustomerId)) AS CustomerName,
                o.WarehouseId,
                COALESCE(w.Name, CONVERT(nvarchar(36), o.WarehouseId)) AS WarehouseName,
                l.ProductVarietyId,
                COALESCE(p.Name, 'Unknown product') AS ProductName,
                COALESCE(
                    CASE
                        WHEN p.Id IS NOT NULL THEN pv.Name
                    END,
                    'Unknown variety'
                ) AS VarietyName,
                l.BatchId,
                l.BatchCode,
                s.Id AS ShipmentId,
                l.Quantity,
                l.UnitPrice,
                l.Currency,
                i.Id AS InvoiceId,
                i.InvoiceNumber,
                i.Status AS InvoiceStatus,
                i.Currency AS InvoiceCurrency,
                CAST(it.Total AS decimal(28, 2)) AS InvoiceTotal,
                CAST(COALESCE(pay.AmountPaid, 0) AS decimal(28, 2)) AS AmountPaid,
                CAST(COALESCE(pay.PaidInPeriod, 0) AS decimal(28, 2)) AS PaidInPeriod,
                CASE
                    WHEN i.Status = 3
                    AND COALESCE(pay.AmountPaid, 0) - COALESCE(refunds.Amount, 0) >= it.Total - COALESCE(cr.Total, 0) THEN CASE
                        WHEN cr.LastCreditAtUtc IS NULL
                        OR pay.LastPaidAtUtc > cr.LastCreditAtUtc THEN pay.LastPaidAtUtc
                        ELSE cr.LastCreditAtUtc
                    END
                END AS FullyPaidAtUtc,
                CAST(ot.Total AS decimal(28, 2)) AS OrderTotal,
                CAST(COALESCE(cr.Total, 0) AS decimal(28, 2)) AS InvoiceCredits,
                CAST(COALESCE(lc.Total, 0) AS decimal(28, 2)) AS LineCredits,
                COALESCE(lc.Restocked, 0) AS RestockedQuantity,
                CAST(COALESCE(it.Total, 0) - COALESCE(cr.Total, 0) AS decimal(28, 2)) AS NetInvoiceTotal,
                CAST(COALESCE(refunds.Amount, 0) AS decimal(28, 2)) AS AmountRefunded,
                CAST(COALESCE(refunds.InPeriod, 0) AS decimal(28, 2)) AS RefundedInPeriod
            FROM
                sales.SalesOrders o
                JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
                LEFT JOIN partners.Customers c ON c.Id = o.CustomerId
                AND c.TenantId = o.TenantId
                LEFT JOIN warehousing.Warehouses w ON w.Id = o.WarehouseId
                AND w.TenantId = o.TenantId
                LEFT JOIN catalog.ProductVarieties pv ON pv.Id = l.ProductVarietyId
                LEFT JOIN catalog.Products p ON p.Id = pv.ProductId
                AND p.TenantId = o.TenantId
                LEFT JOIN logistics.InboundShipmentLines sl ON sl.Id = l.BatchId
                AND sl.ProductVarietyId = l.ProductVarietyId
                LEFT JOIN logistics.InboundShipments s ON s.Id = sl.ShipmentId
                AND s.TenantId = o.TenantId
                AND s.OriginCountry = l.OriginCountry
                LEFT JOIN finance.CustomerInvoices i ON i.TenantId = o.TenantId
                AND i.SalesOrderId = o.Id
                AND i.CustomerId = o.CustomerId
                OUTER APPLY (
                    SELECT
                        SUM(il.Quantity * il.UnitPrice) AS Total
                    FROM
                        finance.CustomerInvoiceLines il
                    WHERE
                        il.CustomerInvoiceId = i.Id
                ) it
                CROSS APPLY (
                    SELECT
                        SUM(ol.Quantity * ol.UnitPrice) AS Total
                    FROM
                        sales.SalesOrderLines ol
                    WHERE
                        ol.SalesOrderId = o.Id
                ) ot
                OUTER APPLY (
                    SELECT
                        SUM(cp.Amount) AS AmountPaid,
                        SUM(
                            CASE
                                WHEN cp.PaidAtUtc >= @FromUtc
                                AND cp.PaidAtUtc < @ToUtc THEN cp.Amount
                                ELSE 0
                            END
                        ) AS PaidInPeriod,
                        MAX(cp.PaidAtUtc) AS LastPaidAtUtc
                    FROM
                        finance.CustomerPayments cp
                    WHERE
                        cp.CustomerInvoiceId = i.Id
                ) pay
                OUTER APPLY (
                    SELECT
                        SUM(Amount) AS Total,
                        MAX(IssuedAtUtc) AS LastCreditAtUtc
                    FROM
                        finance.CustomerCreditNotes
                    WHERE
                        CustomerInvoiceId = i.Id
                ) cr
                OUTER APPLY (
                    SELECT SUM(r.Amount) AS Amount,
                        SUM(CASE WHEN r.RefundedAtUtc >= @FromUtc AND r.RefundedAtUtc < @ToUtc
                            THEN r.Amount ELSE 0 END) AS InPeriod
                    FROM finance.CustomerRefunds r
                    WHERE r.CustomerInvoiceId = i.Id
                ) refunds
                OUTER APPLY (
                    SELECT
                        SUM(Amount) AS Total,
                        SUM(RestockedQuantity) AS Restocked
                    FROM
                        finance.CustomerCreditNotes
                    WHERE
                        CustomerInvoiceId = i.Id
                        AND SalesOrderLineId = l.Id
                ) lc
            WHERE
                o.TenantId = @TenantId
                AND o.Status = 5
                AND (
                    (
                        @DateBasis = 'Sales'
                        AND o.FulfilledAtUtc >= @FromUtc
                        AND o.FulfilledAtUtc < @ToUtc
                    )
                    OR (
                        @DateBasis = 'Payments'
                        AND (
                            pay.PaidInPeriod > 0
                            OR refunds.InPeriod > 0
                            OR EXISTS (
                                SELECT
                                    1
                                FROM
                                    finance.CustomerCreditNotes cn
                                WHERE
                                    cn.CustomerInvoiceId = i.Id
                                    AND cn.IssuedAtUtc >= @FromUtc
                                    AND cn.IssuedAtUtc < @ToUtc
                            )
                        )
                    )
                )
                AND (
                    @WarehouseId IS NULL
                    OR o.WarehouseId = @WarehouseId
                )
                AND (
                    @CustomerId IS NULL
                    OR o.CustomerId = @CustomerId
                )
            ORDER BY
                o.FulfilledAtUtc DESC,
                o.Id,
                l.Id;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ProfitabilitySale>(new CommandDefinition(sql,
            new
            {
                TenantId = tenantId,
                query.FromUtc,
                query.ToUtc,
                query.WarehouseId,
                query.CustomerId,
                query.DateBasis
            }, cancellationToken: cancellationToken))).AsList();
    }
}
