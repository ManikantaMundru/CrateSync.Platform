using CrateSync.Platform.IntegrationContracts.Sales;

namespace CrateSync.Platform.Finance.Application.Abstractions;

public interface ICustomerInvoiceIssuanceService
{
    Task IssueAsync(SalesOrderFulfilledIntegrationEvent notification, CancellationToken cancellationToken);
}
