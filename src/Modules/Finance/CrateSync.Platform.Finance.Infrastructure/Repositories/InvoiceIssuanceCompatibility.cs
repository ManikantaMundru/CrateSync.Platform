using System.Text.Json;
using CrateSync.Platform.Finance.Application.Abstractions;
using CrateSync.Platform.Finance.Application.Credit;
using CrateSync.Platform.Finance.Contracts;
using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using CrateSync.Platform.Finance.Infrastructure.Read;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CrateSync.Platform.Finance.Infrastructure.Repositories;

internal sealed class InvoiceIssuanceCompatibility(
    FinanceDbContext db,
    ICustomerInvoiceRepository repository,
    IFinanceUnitOfWork unitOfWork,
    ICustomerCreditService creditService,
    TimeProvider clock) : IInvoiceIssuanceCompatibility
{
    public async Task<InvoicePreparation> PrepareAsync(
        InvoicePreparationRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        var sqlTransaction = transaction.GetDbTransaction();

        var settings = await FinanceSettingsService.ReadAsync(
            connection, sqlTransaction, request.TenantId, cancellationToken);
        var terms = await creditService.GetTermsAsync(
            request.TenantId, request.CustomerId, request.Currency, cancellationToken)
            ?? settings.DefaultPaymentTermsDays;

        // Prepare the existing version-one document shape without persisting a Finance invoice.
        var draft = CustomerInvoice.Create(
            request.TenantId, request.CustomerId, request.SalesOrderId,
            "PREPARATION", new Currency(request.Currency),
            request.Lines.Select(line => new CustomerInvoiceLineSnapshot(
                line.ProductVarietyId, line.Quantity, line.PackSize, line.UnitPrice, request.Currency)),
            request.InvoiceDateUtc, clock.GetUtcNow(), terms);

        var snapshot = await InvoiceSnapshotReader.ReadAsync(
            connection, sqlTransaction, draft, settings, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new InvoicePreparation(settings.SequentialInvoices, settings.InvoicePrefix,
            settings.NumberFormat, draft.DueAtUtc, JsonSerializer.Serialize(snapshot));
    }

    public async Task RegisterAsync(FinanceInvoiceRegistration invoice, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await DocumentNumberAllocator.LockAsync(db.Database.GetDbConnection(), transaction.GetDbTransaction(),
            $"CrateSync:Invoice:{invoice.TenantId:N}", cancellationToken);

        var existing = await repository.GetBySalesOrderIdAsync(
            invoice.TenantId, invoice.SalesOrderId, cancellationToken);
        if (existing is not null)
        {
            if (existing.Id.Value != invoice.InvoiceId || existing.InvoiceNumber != invoice.InvoiceNumber)
                throw new InvalidOperationException("Finance and Invoicing identifiers do not match.");

            await transaction.CommitAsync(cancellationToken);
            return;
        }

        var receivable = CustomerInvoice.RegisterIssuedDocument(
            CustomerInvoiceId.From(invoice.InvoiceId), invoice.TenantId, invoice.CustomerId,
            invoice.SalesOrderId, invoice.InvoiceNumber, new Currency(invoice.Currency),
            invoice.InvoiceDateUtc, clock.GetUtcNow(), invoice.DueAtUtc,
            invoice.Lines.Select(line => (CustomerInvoiceLineId.From(line.Id),
                line.ProductVarietyId, line.Quantity, line.PackSize, line.UnitPrice)),
            invoice.SnapshotJson);

        repository.Add(receivable);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
