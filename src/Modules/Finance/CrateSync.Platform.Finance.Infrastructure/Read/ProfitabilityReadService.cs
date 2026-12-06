using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Finance.Application.Profitability;
using Dapper;

namespace CrateSync.Platform.Finance.Infrastructure.Read;

internal sealed class ProfitabilityReadService(ISqlConnectionFactory connectionFactory) : IProfitabilityReadService
{
    public async Task<IReadOnlyCollection<ProfitabilitySale>> SearchAsync(Guid tenantId, SearchProfitabilityQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT l.Id AS LineId, o.Id AS OrderId, o.OrderNumber, o.FulfilledAtUtc,
                o.CustomerId, COALESCE(c.Name, CONVERT(nvarchar(36),o.CustomerId)) AS CustomerName,
                o.WarehouseId, COALESCE(w.Name, CONVERT(nvarchar(36),o.WarehouseId)) AS WarehouseName,
                l.ProductVarietyId, COALESCE(p.Name,'Unknown product') AS ProductName,
                COALESCE(CASE WHEN p.Id IS NOT NULL THEN pv.Name END, 'Unknown variety') AS VarietyName,
                l.BatchId, l.BatchCode, s.Id AS ShipmentId, l.Quantity, l.UnitPrice, l.Currency
            FROM sales.SalesOrders o
            JOIN sales.SalesOrderLines l ON l.SalesOrderId=o.Id
            LEFT JOIN partners.Customers c ON c.Id=o.CustomerId AND c.TenantId=o.TenantId
            LEFT JOIN warehousing.Warehouses w ON w.Id=o.WarehouseId AND w.TenantId=o.TenantId
            LEFT JOIN catalog.ProductVarieties pv ON pv.Id=l.ProductVarietyId
            LEFT JOIN catalog.Products p ON p.Id=pv.ProductId AND p.TenantId=o.TenantId
            LEFT JOIN logistics.InboundShipmentLines sl ON sl.Id=l.BatchId AND sl.ProductVarietyId=l.ProductVarietyId
            LEFT JOIN logistics.InboundShipments s ON s.Id=sl.ShipmentId AND s.TenantId=o.TenantId AND s.OriginCountry=l.OriginCountry
            WHERE o.TenantId=@TenantId AND o.Status=5
                AND o.FulfilledAtUtc>=@FromUtc AND o.FulfilledAtUtc<@ToUtc
                AND (@WarehouseId IS NULL OR o.WarehouseId=@WarehouseId)
                AND (@CustomerId IS NULL OR o.CustomerId=@CustomerId)
            ORDER BY o.FulfilledAtUtc DESC,o.Id,l.Id;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return (await connection.QueryAsync<ProfitabilitySale>(new CommandDefinition(sql,
            new { TenantId=tenantId, query.FromUtc, query.ToUtc, query.WarehouseId, query.CustomerId }, cancellationToken: cancellationToken))).AsList();
    }
}
