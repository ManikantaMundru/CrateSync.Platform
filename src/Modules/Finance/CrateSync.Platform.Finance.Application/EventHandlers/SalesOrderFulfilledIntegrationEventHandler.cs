using CrateSync.Platform.BuildingBlocks.Application.Events;
using CrateSync.Platform.Finance.Application.Abstractions;
using CrateSync.Platform.IntegrationContracts.Sales;

namespace CrateSync.Platform.Finance.Application.EventHandlers;

internal sealed class SalesOrderFulfilledIntegrationEventHandler(
    ICustomerInvoiceIssuanceService issuanceService)
    : IIntegrationEventHandler<SalesOrderFulfilledIntegrationEvent>
{
    public Task Handle(
        SalesOrderFulfilledIntegrationEvent notification,
        CancellationToken cancellationToken) =>
        issuanceService.IssueAsync(notification, cancellationToken);
}
