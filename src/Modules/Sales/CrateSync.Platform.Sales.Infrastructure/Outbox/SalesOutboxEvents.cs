using System.Text.Json;
using CrateSync.Platform.IntegrationContracts.Sales;
using CrateSync.Platform.Sales.Domain.Orders;
using CrateSync.Platform.Sales.Domain.Orders.Events;

namespace CrateSync.Platform.Sales.Infrastructure.Outbox;

internal static class SalesOutboxEvents
{
    internal const string OrderFulfilled = "sales.order-fulfilled.v1";

    public static SalesOutboxMessage Create(SalesOrder order, SalesOrderFulfilledDomainEvent domainEvent)
    {
        var lines = order.Lines.Select(line => new SalesOrderFulfilledLineIntegrationContract(
            line.Id.Value, line.ProductVarietyId, line.Quantity.Value, line.PackSize.Value,
            line.UnitPrice.Amount, line.UnitPrice.Currency.Code)).ToArray();

        var integrationEvent = new SalesOrderFulfilledIntegrationEvent(
            order.TenantId, order.Id.Value, order.CustomerId, order.OrderNumber.Value,
            lines, domainEvent.OccurredOnUtc);

        return new SalesOutboxMessage(integrationEvent.Id, order.TenantId, OrderFulfilled,
            JsonSerializer.Serialize(integrationEvent), integrationEvent.OccurredAtUtc);
    }
}
