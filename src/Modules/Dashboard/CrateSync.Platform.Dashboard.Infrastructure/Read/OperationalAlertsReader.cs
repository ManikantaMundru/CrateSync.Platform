using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Dashboard.Application.Alerts.GetOperationalAlerts;
using CrateSync.Platform.Dashboard.Contracts;
using Dapper;

namespace CrateSync.Platform.Dashboard.Infrastructure.Read;

internal sealed class OperationalAlertsReader(ISqlConnectionFactory factory)
    : IOperationalAlertsReader
{
    public async Task<OperationalAlerts> GetAsync(
        GetOperationalAlertsQuery query,
        CancellationToken cancellationToken)
    {
        var scope = query.Scope;
        if (scope.IsEmpty)
            return new(query.AsOfUtc, 0, 0, 0, 0, null);

        const string sql = """
            SELECT COUNT_BIG(*)
            FROM inventory.InventoryBalances b
            WHERE b.TenantId = @TenantId
                AND (@TenantWide = 1 OR b.WarehouseId IN @WarehouseIds)
                AND b.OnHand > b.Reserved
                AND b.OriginalReceivedAtUtc < DATEADD(day, -30, @AsOfUtc);

            SELECT COUNT_BIG(*)
            FROM inventory.InventoryBalances b
            WHERE b.TenantId = @TenantId
                AND (@TenantWide = 1 OR b.WarehouseId IN @WarehouseIds)
                AND b.OnHand <= b.Reserved;

            SELECT COUNT_BIG(*)
            FROM sales.SalesOrders o
            WHERE o.TenantId = @TenantId
                AND (@TenantWide = 1 OR o.WarehouseId IN @WarehouseIds)
                AND o.Status IN (2, 3);

            SELECT COUNT_BIG(*)
            FROM logistics.ShipmentDeliveries d
            JOIN logistics.InboundShipments s ON s.Id = d.ShipmentId
            WHERE s.TenantId = @TenantId
                AND (@TenantWide = 1 OR d.WarehouseId IN @WarehouseIds)
                AND s.Status <> 7 AND d.Status IN (2, 5);
            """;

        const string overdueSql = """
            SELECT COUNT_BIG(*)
            FROM finance.CustomerInvoices i
            JOIN sales.SalesOrders o
                ON o.Id = i.SalesOrderId AND o.TenantId = i.TenantId
            OUTER APPLY (SELECT SUM(Quantity * UnitPrice) AS Total
                FROM finance.CustomerInvoiceLines WHERE CustomerInvoiceId = i.Id) l
            OUTER APPLY (SELECT SUM(Amount) AS Total
                FROM finance.CustomerCreditNotes WHERE CustomerInvoiceId = i.Id) c
            OUTER APPLY (SELECT SUM(Amount) AS Total
                FROM finance.CustomerPayments WHERE CustomerInvoiceId = i.Id) p
            OUTER APPLY (SELECT SUM(Amount) AS Total
                FROM finance.CustomerRefunds WHERE CustomerInvoiceId = i.Id) r
            WHERE i.TenantId = @TenantId
                AND (@TenantWide = 1 OR o.WarehouseId IN @WarehouseIds)
                AND i.Status IN (1, 2, 3)
                AND i.DueAtUtc < @AsOfUtc
                AND COALESCE(l.Total, 0) - COALESCE(c.Total, 0)
                    - COALESCE(p.Total, 0) + COALESCE(r.Total, 0) > 0;
            """;

        var parameters = new
        {
            scope.TenantId,
            scope.TenantWide,
            scope.WarehouseIds,
            query.AsOfUtc
        };

        await using var connection = await factory.OpenConnectionAsync(cancellationToken);
        long ageing;
        long unavailable;
        long dispatch;
        long receipt;

        using (var result = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken)))
        {
            ageing = await result.ReadSingleAsync<long>();
            unavailable = await result.ReadSingleAsync<long>();
            dispatch = await result.ReadSingleAsync<long>();
            receipt = await result.ReadSingleAsync<long>();
        }

        long? overdue = query.IncludeCollections
            ? await connection.ExecuteScalarAsync<long>(
                new CommandDefinition(overdueSql, parameters, cancellationToken: cancellationToken))
            : null;

        return new(query.AsOfUtc, ageing, unavailable, dispatch, receipt, overdue);
    }
}
