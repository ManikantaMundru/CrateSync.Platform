using System.Text.Json;
using CrateSync.Platform.Finance.Infrastructure.Read;
using CrateSync.Platform.Finance.Application.Abstractions;
using CrateSync.Platform.Finance.Application.Credit;
using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using CrateSync.Platform.IntegrationContracts.Sales;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CrateSync.Platform.Finance.Infrastructure.Repositories;

internal sealed class CustomerInvoiceIssuanceService(
    FinanceDbContext db,
    ICustomerInvoiceRepository repository,
    IFinanceUnitOfWork unitOfWork,
    ICustomerCreditService creditService,
    TimeProvider clock) : ICustomerInvoiceIssuanceService
{
    public async Task IssueAsync(
        SalesOrderFulfilledIntegrationEvent notification,
        CancellationToken cancellationToken)
    {
        if (notification.Lines.Count == 0)
            return;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        var sqlTransaction = transaction.GetDbTransaction();

        await DocumentNumberAllocator.LockAsync(
            connection, sqlTransaction, $"CrateSync:Invoice:{notification.TenantId:N}", cancellationToken);

        var existing = await repository.GetBySalesOrderIdAsync(
            notification.TenantId, notification.SalesOrderId, cancellationToken);
        if (existing is not null)
            return;

        var currency = notification.Lines.First().Currency;
        if (notification.Lines.Any(line => !string.Equals(line.Currency, currency, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("A customer invoice cannot contain multiple currencies.");

        var now = clock.GetUtcNow();
        var settings = await FinanceSettingsService.ReadAsync(
            connection, sqlTransaction, notification.TenantId, cancellationToken);
        var terms = await creditService.GetTermsAsync(
            notification.TenantId, notification.CustomerId, currency, cancellationToken)
            ?? settings.DefaultPaymentTermsDays;

        var invoiceNumber = settings.SequentialInvoices
            ? await DocumentNumberAllocator.NextAsync(connection, sqlTransaction,
                notification.TenantId, "Invoice", settings.InvoicePrefix, settings.NumberFormat, now, cancellationToken)
            : $"INV-{notification.SalesOrderId:N}";

        var invoice = CustomerInvoice.Create(
            notification.TenantId,
            notification.CustomerId,
            notification.SalesOrderId,
            invoiceNumber,
            new Currency(currency),
            notification.Lines.Select(line => new CustomerInvoiceLineSnapshot(
                line.ProductVarietyId, line.Quantity, line.PackSize, line.UnitPrice, line.Currency)),
            notification.OccurredAtUtc,
            now,
            terms);

        var document = await InvoiceSnapshotReader.ReadAsync(
            connection, sqlTransaction, invoice, settings, cancellationToken);
        invoice.CaptureDocumentSnapshot(JsonSerializer.Serialize(document));

        repository.Add(invoice);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
