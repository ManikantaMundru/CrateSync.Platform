using CrateSync.Platform.Finance.Contracts;
using CrateSync.Platform.IntegrationContracts.Sales;
using CrateSync.Platform.Invoicing.Contracts;
using MediatR;

namespace CrateSync.Platform.Api.Orchestration;

/// <summary>
/// Transitional orchestration. Invoicing commits the commercial document first;
/// Finance registers the same document for settlement. The Sales outbox retries
/// the entire handler if either operation fails.
/// </summary>
internal sealed class SalesOrderInvoiceIssuanceHandler(
    IInvoiceIssuanceService invoicing,
    IInvoiceIssuanceCompatibility finance) : INotificationHandler<SalesOrderFulfilledIntegrationEvent>
{
    public async Task Handle(SalesOrderFulfilledIntegrationEvent notification, CancellationToken cancellationToken)
    {
        if (notification.Lines.Count == 0)
            throw new InvalidOperationException("Cannot issue an invoice without lines.");

        var invoice = await invoicing.FindAsync(notification.TenantId, notification.SalesOrderId, cancellationToken);
        if (invoice is null)
        {
            var currency = notification.Lines.First().Currency;
            if (notification.Lines.Any(line => !string.Equals(line.Currency, currency, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("An invoice cannot contain multiple currencies.");

            var preparation = await finance.PrepareAsync(new InvoicePreparationRequest(
                notification.TenantId, notification.CustomerId, notification.SalesOrderId, currency,
                notification.OccurredAtUtc, notification.Lines.Select(line => new InvoicePreparationLine(
                    line.ProductVarietyId, line.Quantity, line.PackSize, line.UnitPrice)).ToArray()), cancellationToken);

            invoice = await invoicing.IssueAsync(new IssueInvoiceRequest(
                notification.TenantId, notification.CustomerId, notification.SalesOrderId, currency,
                notification.OccurredAtUtc, preparation.DueAtUtc, preparation.SequentialInvoices,
                preparation.Prefix, preparation.NumberFormat, preparation.SnapshotJson,
                notification.Lines.Select(line => new IssueInvoiceLine(
                    line.ProductVarietyId, line.Quantity, line.PackSize, line.UnitPrice)).ToArray()), cancellationToken);
        }

        await finance.RegisterAsync(new FinanceInvoiceRegistration(
            invoice.Id, invoice.TenantId, invoice.CustomerId, invoice.SalesOrderId, invoice.InvoiceNumber,
            invoice.Currency, invoice.InvoiceDateUtc, invoice.DueAtUtc, invoice.SnapshotJson,
            invoice.Lines.Select(line => new FinanceInvoiceLine(
                line.Id, line.ProductVarietyId, line.Quantity, line.PackSize, line.UnitPrice)).ToArray()),
            cancellationToken);
    }
}
